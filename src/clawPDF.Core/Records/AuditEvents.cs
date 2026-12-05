using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Principal;
using ButeoPDF.Core.Actions;
using ButeoPDF.Core.Jobs;
using NLog;

namespace ButeoPDF.Core.Records
{
    /// <summary>
    ///     Builds the audit events and sends them to the audit trail (files) and the Windows Event Log, for the SIEM.
    /// </summary>
    /// <remarks>
    ///     The field names follow the Elastic Common Schema (ECS) so that SIEMs map them without custom parsing:
    ///     @timestamp (UTC), event.*, user.*, host.*, file.*, service.*; the ButeoPDF specific ones are buteopdf.*.
    ///     No document content and no passwords are written, and e-mail recipients are reduced to their domains.
    /// </remarks>
    public static class AuditEvents
    {
        private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

        private static string _userSid;

        /// <summary>
        ///     One event for every output file of a conversion, with its hash and the folder it was written to.
        /// </summary>
        public static void Conversion(IJob job, IList<string> files, bool success, string error, DateTime utcNow)
        {
            var settings = job.Profile.RecordMetadata;
            var targets = files != null && files.Count > 0 ? files : new List<string> { null };
            foreach (var file in targets)
            {
                var entry = Base(job, "conversion", success, error, utcNow);
                entry["buteopdf.destination.type"] = "folder";
                if (file != null)
                {
                    entry["file.name"] = Path.GetFileName(file);
                    entry["file.directory"] = Path.GetDirectoryName(file) ?? "";
                    entry["buteopdf.destination.address"] = Path.GetDirectoryName(file) ?? "";
                    if (File.Exists(file))
                    {
                        entry["file.size"] = new FileInfo(file).Length;
                        entry["file.hash.sha256"] = RecordSidecar.Hash(file);
                    }
                }

                Send(job, entry, success ? EventLogSink.ConversionSucceeded : EventLogSink.ConversionFailed, success);
            }
        }

        /// <summary>
        ///     One event for the delivery of the documents by an action (FTP, e-mail, printer, script).
        /// </summary>
        public static void Delivery(IJob job, IAction action, ActionResult result, DateTime utcNow)
        {
            if (!Describe(job, action, out var type, out var address))
                return;

            var success = result == null || result.Success;
            var entry = Base(job, "delivery", success, success ? null : "action error " + result[0], utcNow);
            entry["buteopdf.destination.type"] = type;
            entry["buteopdf.destination.address"] = address;
            entry["buteopdf.file_count"] = job.OutputFiles.Count;
            if (!success)
                entry["event.code"] = result[0].ToString(CultureInfo.InvariantCulture);

            Send(job, entry, success ? EventLogSink.DeliverySucceeded : EventLogSink.DeliveryFailed, success);
        }

        private static IDictionary<string, object> Base(IJob job, string action, bool success, string error,
            DateTime utcNow)
        {
            var metadata = job.JobInfo.Metadata;
            var entry = new Dictionary<string, object>
            {
                {"@timestamp", utcNow.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture)},
                {"event.id", Guid.NewGuid().ToString("D")},
                {"event.kind", "event"},
                {"event.category", "file"},
                {"event.action", action},
                {"event.name", "buteopdf." + action},
                {"event.dataset", "buteopdf.audit"},
                {"event.outcome", success ? "success" : "failure"},
                {"buteopdf.schema_version", AuditTrail.SchemaVersion},
                {"service.name", "ButeoPDF"},
                {"service.version", metadata.Producer.Replace("ButeoPDF ", "")},
                {"user.name", Environment.UserName},
                {"user.domain", Environment.UserDomainName},
                {"user.id", UserSid()},
                {"host.name", Environment.MachineName},
                {"buteopdf.profile", job.Profile.Name ?? ""},
                {"buteopdf.profile_id", job.Profile.Guid ?? ""},
                {"buteopdf.output_format", job.Profile.OutputFormat.ToString()},
                {"buteopdf.record_id", metadata.RecordId ?? ""},
                {"buteopdf.reference", metadata.Reference ?? ""}
            };
            if (!string.IsNullOrEmpty(error))
                entry["event.reason"] = error;
            return entry;
        }

        private static void Send(IJob job, IDictionary<string, object> entry, int eventLogId, bool success)
        {
            var settings = job.Profile.RecordMetadata;
            var now = DateTime.UtcNow;

            var folder = AuditTrail.FolderFor(settings.AuditFolder);
            var written = new List<IDictionary<string, object>>();
            AuditTrail.Append(folder, entry, now, written);

            if (settings.WriteEventLog)
                EventLogSink.TryWrite(eventLogId, success, MiniJson.Write(entry, false));

            // the syslog collector gets the lines as they are in the file (checkpoint included, with prev and hash)
            SyslogSink.Enqueue(settings, folder, written);
        }

        /// <summary>
        ///     Describes where an action delivers the documents. Returns false for actions that are not a destination.
        /// </summary>
        private static bool Describe(IJob job, IAction action, out string type, out string address)
        {
            var profile = job.Profile;
            address = "";
            switch (action)
            {
                case RecordMetadataAction _:
                case DefaultViewerAction _:
                    type = "";
                    return false;
                case FtpAction _:
                    type = "ftp";
                    address = (profile.Ftp.Server ?? "") + "/" + (profile.Ftp.Directory ?? "").TrimStart('/');
                    return true;
                case SmtpMailAction _:
                    type = "smtp";
                    address = RecipientDomains(profile.EmailSmtp.Recipients);
                    return true;
                case OutlookAction _:
                    type = "email-client";
                    address = RecipientDomains(profile.EmailOutlook.Recipients);
                    return true;
                case EMailClientAction _:
                    type = "email-client";
                    address = RecipientDomains(profile.EmailClient.Recipients);
                    return true;
                case PrintingAction _:
                    type = "printer";
                    address = profile.Printing.PrinterName ?? "";
                    return true;
                case ScriptAction _:
                    type = "script";
                    address = profile.Scripting.ScriptFile ?? "";
                    return true;
                default:
                    type = action.GetType().Name;
                    return true;
            }
        }

        /// <summary>
        ///     The domains of a list of recipients (the addresses are personal data and are not written to the audit trail).
        /// </summary>
        public static string RecipientDomains(string recipients)
        {
            if (string.IsNullOrWhiteSpace(recipients)) return "(chosen when sending)";

            var domains = recipients.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(r => r.IndexOf('@') >= 0 ? r.Substring(r.LastIndexOf('@') + 1).Trim('>', '<') : "")
                .Where(d => d.Length > 0 && d.IndexOf('<') < 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            return domains.Count == 0 ? "(from tokens)" : string.Join(",", domains);
        }

        private static string UserSid()
        {
            if (_userSid != null) return _userSid;
            try
            {
                _userSid = WindowsIdentity.GetCurrent().User?.Value ?? "";
            }
            catch (Exception ex)
            {
                Logger.Debug(ex, "The user SID could not be read");
                _userSid = "";
            }

            return _userSid;
        }
    }
}
