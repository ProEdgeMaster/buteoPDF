using System;
using System.Collections.Generic;
using System.Globalization;
using ButeoPDF.Core.Settings;
using ButeoPDF.Core.Settings.Enums;
using Microsoft.Win32;
using NLog;

namespace ButeoPDF.Core.Policies
{
    /// <summary>
    ///     Reads the Group Policy settings of ButeoPDF and applies them to the settings objects.
    ///     Policies live under SOFTWARE\Policies\ButeoPDF; the computer policy (HKLM) wins over the user policy (HKCU).
    ///     Policies are only ever read: nothing here writes to a policy key.
    /// </summary>
    public class PolicyManager
    {
        /// <summary>Registry key (below HKLM and HKCU) written by the Group Policy templates.</summary>
        public const string PolicyKey = @"SOFTWARE\Policies\ButeoPDF";

        private static readonly Logger Logger = LogManager.GetCurrentClassLogger();
        private readonly Func<string, object> _reader;

        /// <summary>Creates a manager that reads from the registry.</summary>
        public PolicyManager() : this(name => ReadFromRegistry(PolicyKey, name))
        {
        }

        /// <summary>Creates a manager that reads from another registry key (used by the tests).</summary>
        public PolicyManager(string policyKey) : this(name => ReadFromRegistry(policyKey, name))
        {
        }

        /// <summary>Creates a manager with a custom value source (used by the tests).</summary>
        public PolicyManager(Func<string, object> reader)
        {
            _reader = reader;
        }

        /// <summary>The manager used by the application.</summary>
        public static PolicyManager Current { get; } = new PolicyManager();

        /// <summary>True if at least one policy is configured for this computer or user.</summary>
        public bool AnyPolicyConfigured
        {
            get
            {
                foreach (var name in PolicyNames.All)
                    if (_reader(name) != null)
                        return true;
                return false;
            }
        }

        private static object ReadFromRegistry(string policyKey, string name)
        {
            // computer policy first, then user policy
            foreach (var hive in new[] { RegistryHive.LocalMachine, RegistryHive.CurrentUser })
                try
                {
                    using (var baseKey = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64))
                    using (var key = baseKey.OpenSubKey(policyKey))
                    {
                        var value = key?.GetValue(name);
                        if (value != null) return value;
                    }
                }
                catch (Exception ex)
                {
                    Logger.Warn(ex, "Could not read policy {0} from {1}", name, hive);
                }

            return null;
        }

        /// <summary>True if the policy is configured (and therefore managed by the organisation).</summary>
        public bool IsManaged(string name)
        {
            return _reader(name) != null;
        }

        /// <summary>Reads a text policy. Empty values count as not configured.</summary>
        public bool TryGetString(string name, out string value)
        {
            value = null;
            var raw = _reader(name);
            if (raw == null) return false;

            var text = Convert.ToString(raw, CultureInfo.InvariantCulture)?.Trim();
            if (string.IsNullOrEmpty(text)) return false;

            value = Environment.ExpandEnvironmentVariables(text);
            return true;
        }

        /// <summary>Reads a DWORD policy as a boolean (0 = false, anything else = true).</summary>
        public bool TryGetBool(string name, out bool value)
        {
            value = false;
            var raw = _reader(name);
            if (raw == null) return false;

            try
            {
                value = Convert.ToInt32(raw, CultureInfo.InvariantCulture) != 0;
                return true;
            }
            catch (Exception ex) when (ex is FormatException || ex is InvalidCastException || ex is OverflowException)
            {
                Logger.Warn("Policy {0} has an invalid value and is ignored", name);
                return false;
            }
        }

        /// <summary>True if the policy switches a feature off.</summary>
        public bool IsFeatureDisabled(string name)
        {
            return TryGetBool(name, out var disabled) && disabled;
        }

        /// <summary>Applies the application-wide policies.</summary>
        public void ApplyTo(ApplicationSettings settings)
        {
            if (settings == null) return;

            if (TryGetString(PolicyNames.Language, out var language))
                settings.Language = language;

            if (TryGetEnum<Theme>(PolicyNames.Theme, out var theme))
                settings.Theme = theme;

            if (TryGetEnum<LoggingLevel>(PolicyNames.LoggingLevel, out var level))
                settings.LoggingLevel = level;

            if (TryGetBool(PolicyNames.AskSwitchDefaultPrinter, out var ask))
                settings.AskSwitchDefaultPrinter = ask;

            if (TryGetBool(PolicyNames.PrinterDialogTopMost, out var topMost))
                settings.PrinterDialogTopMost = topMost;
        }

        /// <summary>Applies the conversion policies to one profile.</summary>
        public void ApplyTo(ConversionProfile profile)
        {
            if (profile == null) return;

            if (IsFeatureDisabled(PolicyNames.DisableScripting)) profile.Scripting.Enabled = false;
            if (IsFeatureDisabled(PolicyNames.DisableFtp)) profile.Ftp.Enabled = false;
            ApplyTo(profile.Ftp);
            ApplyTo(profile.EmailSmtp);
            if (IsFeatureDisabled(PolicyNames.DisableSmtp)) profile.EmailSmtp.Enabled = false;
            if (IsFeatureDisabled(PolicyNames.DisableEmailClient))
            {
                profile.EmailClient.Enabled = false;
                profile.EmailOutlook.Enabled = false;
            }

            if (IsFeatureDisabled(PolicyNames.DisableOpenViewer)) profile.OpenViewer = false;
            if (IsFeatureDisabled(PolicyNames.DisableCustomGhostscriptParameters))
                profile.Ghostscript.AdditionalGsParameters = "";

            if (TryGetString(PolicyNames.OutputFolder, out var folder))
            {
                profile.AutoSave.Enabled = true;
                profile.AutoSave.TargetDirectory = folder;
            }

            if (TryGetEnum<OutputFormat>(PolicyNames.OutputFormat, out var format))
                profile.OutputFormat = format;

            if (TryGetString(PolicyNames.OcrLanguage, out var ocrLanguage))
                profile.OCRSettings.OCRLanguage = ocrLanguage;

            if (TryGetInt(PolicyNames.OcrResolution, out var dpi))
                profile.OCRSettings.OCRResolution = OCRSettings.NormalizeResolution(dpi);

            if (TryGetBool(PolicyNames.AccessibleDocument, out var accessible))
                profile.PdfSettings.AccessibleDocument = accessible;
            if (TryGetString(PolicyNames.DocumentLanguage, out var documentLanguage))
                profile.PdfSettings.DocumentLanguage = documentLanguage;

            ApplyTo(profile.RecordMetadata);
        }

        /// <summary>
        ///     Applies the audit policies: the audit trail can be made mandatory and the syslog destination set; a server
        ///     given by policy replaces the one of the profile and switches the syslog on.
        /// </summary>
        public void ApplyTo(RecordMetadataSettings record)
        {
            if (record == null) return;

            if (IsFeatureDisabled(PolicyNames.RequireAuditTrail))
            {
                record.Enabled = true;
                record.WriteEventLog = true;
            }

            if (TryGetString(PolicyNames.AuditFolder, out var folder)) record.AuditFolder = folder;

            if (TryGetString(PolicyNames.SyslogHost, out var host))
            {
                record.SyslogEnabled = true;
                record.SyslogHost = host;
                if (TryGetInt(PolicyNames.SyslogPort, out var port) && port > 0 && port < 65536)
                    record.SyslogPort = port;
                if (TryGetString(PolicyNames.SyslogFormat, out var format) &&
                    (format.Equals("json", StringComparison.OrdinalIgnoreCase) ||
                     format.Equals("cef", StringComparison.OrdinalIgnoreCase)))
                    record.SyslogFormat = format.ToLowerInvariant();
                if (TryGetString(PolicyNames.SyslogFraming, out var framing) &&
                    (framing.Equals("octet", StringComparison.OrdinalIgnoreCase) ||
                     framing.Equals("newline", StringComparison.OrdinalIgnoreCase)))
                    record.SyslogFraming = framing.ToLowerInvariant();
                if (TryGetString(PolicyNames.SyslogServerThumbprint, out var thumbprint))
                    record.SyslogServerThumbprint = thumbprint;
            }

            // plain syslog is forbidden by policy
            if (IsFeatureDisabled(PolicyNames.RequireSecureSyslog)) record.SyslogUseTls = true;
        }

        /// <summary>Plain FTP is forbidden by policy: such a profile uses FTPS with explicit TLS instead.</summary>
        public void ApplyTo(Ftp ftp)
        {
            if (ftp == null) return;

            if (IsFeatureDisabled(PolicyNames.RequireSecureFtp) && ftp.Security == FtpSecurity.None)
                ftp.Security = FtpSecurity.ExplicitTls;
        }

        /// <summary>The size (MB) above which the Outlook action warns: the policy if set, else the profile value.</summary>
        public int GetOutlookAttachmentWarningMb(int profileValue)
        {
            return TryGetInt(PolicyNames.OutlookAttachmentWarningMb, out var limit) && limit >= 0 ? limit : profileValue;
        }

        /// <summary>Days after which an unfinished print job is removed from the spool folder: the policy if set.</summary>
        public int GetSpoolRetentionDays(int defaultDays)
        {
            return TryGetInt(PolicyNames.SpoolRetentionDays, out var days) && days >= 0 && days <= 3650
                ? days
                : defaultDays;
        }

        /// <summary>True if the SMTP policies are enforced: users cannot change the values they set.</summary>
        public bool SmtpEnforced => TryGetBool(PolicyNames.SmtpEnforce, out var enforce) && enforce;

        /// <summary>True if the SMTP value is set by policy and enforced, so the settings window must lock it.</summary>
        public bool IsSmtpLocked(string name)
        {
            return SmtpEnforced && IsManaged(name);
        }

        /// <summary>
        ///     Applies the SMTP policies. Without "SmtpEnforce" they only give defaults to a profile that has no server
        ///     yet; with it they always replace the values of the profile. A policy that forbids unencrypted SMTP
        ///     applies in both cases.
        /// </summary>
        public void ApplyTo(EmailSmtp smtp)
        {
            if (smtp == null) return;

            var enforce = SmtpEnforced;
            var defaults = enforce || string.IsNullOrWhiteSpace(smtp.Server);

            if (defaults)
            {
                if (TryGetString(PolicyNames.SmtpServer, out var server)) smtp.Server = server;
                if (TryGetInt(PolicyNames.SmtpPort, out var port) && port > 0 && port < 65536) smtp.Port = port;
                if (TryGetEnum<SmtpSecurity>(PolicyNames.SmtpSecurity, out var security)) smtp.Security = security;
                if (TryGetEnum<SmtpAuthMode>(PolicyNames.SmtpAuthMode, out var mode)) smtp.AuthMode = mode;
                if (TryGetBool(PolicyNames.SmtpAllowNtlm, out var ntlm)) smtp.AllowNtlm = ntlm;
                if (TryGetBool(PolicyNames.SmtpFallbackToPassword, out var fallback)) smtp.FallbackToPassword = fallback;
                if ((enforce || string.IsNullOrWhiteSpace(smtp.Address)) &&
                    TryGetString(PolicyNames.SmtpSender, out var sender))
                    smtp.Address = sender;
            }

            if (IsFeatureDisabled(PolicyNames.RequireSecureSmtp) && smtp.Security == SmtpSecurity.None)
                smtp.Security = SmtpSecurity.StartTls;
        }

        /// <summary>Applies all policies to the complete settings.</summary>
        public void ApplyTo(clawPDFSettings settings)
        {
            if (settings == null) return;

            ApplyTo(settings.ApplicationSettings);
            foreach (var profile in settings.ConversionProfiles) ApplyTo(profile);
        }

        private bool TryGetInt(string name, out int value)
        {
            value = 0;
            var raw = _reader(name);
            if (raw == null) return false;

            try
            {
                value = Convert.ToInt32(raw, CultureInfo.InvariantCulture);
                return true;
            }
            catch (Exception ex) when (ex is FormatException || ex is InvalidCastException || ex is OverflowException)
            {
                Logger.Warn("Policy {0} has an invalid value and is ignored", name);
                return false;
            }
        }

        private bool TryGetEnum<T>(string name, out T value) where T : struct
        {
            value = default(T);
            if (!TryGetString(name, out var text)) return false;

            if (Enum.TryParse(text, true, out value) && Enum.IsDefined(typeof(T), value)) return true;

            Logger.Warn("Policy {0} has the unknown value '{1}' and is ignored", name, text);
            return false;
        }

        /// <summary>Names of the policies that are currently configured (for the log).</summary>
        public IList<string> ConfiguredPolicies()
        {
            var list = new List<string>();
            foreach (var name in PolicyNames.All)
                if (_reader(name) != null)
                    list.Add(name);
            return list;
        }
    }
}
