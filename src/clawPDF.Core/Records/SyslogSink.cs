using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using ButeoPDF.Core.Settings;
using NLog;

namespace ButeoPDF.Core.Records
{
    /// <summary>
    ///     Sends the audit events to a syslog collector: RFC 5424 messages, framed by octet counting, over TLS (RFC 5425,
    ///     port 6514 by default). The message is the JSON event (ECS field names) or CEF.
    /// </summary>
    /// <remarks>
    ///     A conversion must never fail or wait long because the collector is not reachable. Every message is first
    ///     added to a queue file (syslog-outbox.queue in the audit folder), then the queue is sent with short time-outs.
    ///     What cannot be sent stays in the queue and is sent with the next event. Delivery is at least once (a message
    ///     can arrive twice after a broken connection: the SIEM deduplicates on event.id) and the queue keeps at most
    ///     <see cref="MaxQueued" /> messages; the audit files always hold every event.
    /// </remarks>
    public static class SyslogSink
    {
        public const int MaxQueued = 5000;
        private const int Facility = 13; // log audit
        private const int TimeoutMilliseconds = 3000;
        private const int BatchSize = 200;

        private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

        /// <summary>
        ///     The queue file. It lives outside the audit folder, which users may only append to: in ProgramData\ButeoPDF\Queue
        ///     if the installer created it (users can change the queue), otherwise in the local application data of the user.
        /// </summary>
        public static string QueueFile(string auditFolder)
        {
            var machine = Path.Combine(AuditTrail.MachineFolder, "Queue");
            var folder = Directory.Exists(machine)
                ? machine
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ButeoPDF", "Queue");
            return Path.Combine(folder, "syslog-outbox.queue");
        }

        /// <summary>
        ///     Queues the events and tries to send the queue. Never throws.
        /// </summary>
        public static void Enqueue(RecordMetadataSettings settings, string auditFolder,
            IEnumerable<IDictionary<string, object>> events)
        {
            try
            {
                if (!settings.SyslogEnabled || string.IsNullOrWhiteSpace(settings.SyslogHost)) return;

                var messages = events.Select(e => Format(e, settings.SyslogFormat)).ToList();
                Deliver(settings, auditFolder, messages, (host, port, tls, list) => Send(settings, list));
            }
            catch (Exception ex)
            {
                Logger.Warn(ex, "The audit events could not be queued for syslog");
            }
        }

        /// <summary>
        ///     Adds the messages to the queue and sends the queue. Returns the number of messages still queued.
        /// </summary>
        internal static int Deliver(RecordMetadataSettings settings, string auditFolder, IList<string> messages,
            Func<string, int, bool, IList<string>, int> sender)
        {
            var queueFile = QueueFile(auditFolder);
            Directory.CreateDirectory(Path.GetDirectoryName(queueFile));
            using (var stream = AuditTrail.OpenExclusive(queueFile))
            {
                var queue = ReadQueue(stream);
                queue.AddRange(messages);
                if (queue.Count > MaxQueued)
                {
                    Logger.Warn("The syslog queue holds more than {0} messages; the oldest are dropped from the queue " +
                                "(they are still in the audit files).", MaxQueued);
                    queue.RemoveRange(0, queue.Count - MaxQueued);
                }

                var sent = 0;
                try
                {
                    sent = sender(settings.SyslogHost, settings.SyslogPort, settings.SyslogUseTls, queue);
                }
                catch (Exception ex)
                {
                    Logger.Warn("The audit events could not be sent to the syslog collector {0}:{1}: {2}. They stay in " +
                                "the queue and are sent with the next event.", settings.SyslogHost, settings.SyslogPort,
                        ex.Message);
                }

                queue.RemoveRange(0, Math.Min(sent, queue.Count));
                WriteQueue(stream, queue);
                return queue.Count;
            }
        }

        private static List<string> ReadQueue(FileStream stream)
        {
            stream.Seek(0, SeekOrigin.Begin);
            var text = new StreamReader(stream, new UTF8Encoding(false), false, 4096, true).ReadToEnd();
            return text.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(l => l.TrimEnd('\r')).Where(l => l.Length > 0).ToList();
        }

        private static void WriteQueue(FileStream stream, List<string> queue)
        {
            stream.SetLength(0);
            var bytes = new UTF8Encoding(false).GetBytes(string.Concat(queue.Select(l => l + "\n")));
            stream.Write(bytes, 0, bytes.Length);
            stream.Flush(true);
        }

        /// <summary>
        ///     Sends the messages (in batches) and returns how many were handed to the connection, counted from the start.
        ///     Throws when the connection fails; the batches already sent are lost to the count only if they did not complete.
        /// </summary>
        private static int Send(RecordMetadataSettings settings, IList<string> messages)
        {
            if (messages.Count == 0) return 0;

            using (var client = new TcpClient())
            {
                var connect = client.BeginConnect(settings.SyslogHost, settings.SyslogPort, null, null);
                if (!connect.AsyncWaitHandle.WaitOne(TimeoutMilliseconds) || !client.Connected)
                    throw new TimeoutException("connection timed out");
                client.EndConnect(connect);
                client.SendTimeout = TimeoutMilliseconds;
                client.ReceiveTimeout = TimeoutMilliseconds;

                Stream stream = client.GetStream();
                SslStream ssl = null;
                try
                {
                    if (settings.SyslogUseTls)
                    {
                        ssl = new SslStream(stream, false,
                            (sender, cert, chain, errors) => ValidateServer(settings.SyslogServerThumbprint, cert, errors));
                        ssl.ReadTimeout = TimeoutMilliseconds;
                        ssl.WriteTimeout = TimeoutMilliseconds;
                        ssl.AuthenticateAsClient(settings.SyslogHost, ClientCertificates(settings.SyslogClientCertificate),
                            SslProtocols.None, false);
                        stream = ssl;
                    }

                    var newline = string.Equals(settings.SyslogFraming, "newline", StringComparison.OrdinalIgnoreCase);
                    var sent = 0;
                    while (sent < messages.Count)
                    {
                        var batch = messages.Skip(sent).Take(BatchSize).ToList();
                        var buffer = new List<byte>();
                        foreach (var message in batch)
                        {
                            if (newline)
                            {
                                // one message per line: a message never holds a line break (JSON escapes it, CEF replaces it)
                                var line = message.Replace('\r', ' ').Replace('\n', ' ') + "\n";
                                buffer.AddRange(new UTF8Encoding(false).GetBytes(line));
                                continue;
                            }

                            var bytes = new UTF8Encoding(false).GetBytes(message);
                            buffer.AddRange(Encoding.ASCII.GetBytes(bytes.Length.ToString(CultureInfo.InvariantCulture) + " "));
                            buffer.AddRange(bytes);
                        }

                        stream.Write(buffer.ToArray(), 0, buffer.Count);
                        stream.Flush();
                        sent += batch.Count;
                    }

                    return sent;
                }
                finally
                {
                    ssl?.Dispose();
                }
            }
        }

        private static bool ValidateServer(string thumbprint, X509Certificate certificate, SslPolicyErrors errors)
        {
            if (string.IsNullOrWhiteSpace(thumbprint))
                return errors == SslPolicyErrors.None;

            // pinned certificate: the thumbprint (SHA-1, as in the Windows certificate store, or SHA-256) must match
            if (certificate == null) return false;
            var wanted = new string(thumbprint.Where(Uri.IsHexDigit).ToArray());
            var raw = certificate.GetRawCertData();
            using (var sha1 = SHA1.Create())
            using (var sha256 = SHA256.Create())
            {
                return string.Equals(AuditTrail.Hex(sha1.ComputeHash(raw)), wanted, StringComparison.OrdinalIgnoreCase) ||
                       string.Equals(AuditTrail.Hex(sha256.ComputeHash(raw)), wanted, StringComparison.OrdinalIgnoreCase);
            }
        }

        private static X509CertificateCollection ClientCertificates(string thumbprint)
        {
            var collection = new X509CertificateCollection();
            if (string.IsNullOrWhiteSpace(thumbprint)) return collection;

            var wanted = new string(thumbprint.Where(Uri.IsHexDigit).ToArray());
            foreach (var location in new[] { StoreLocation.CurrentUser, StoreLocation.LocalMachine })
            {
                var store = new X509Store(StoreName.My, location);
                try
                {
                    store.Open(OpenFlags.ReadOnly);
                    var found = store.Certificates.Find(X509FindType.FindByThumbprint, wanted, false);
                    if (found.Count > 0)
                    {
                        collection.Add(found[0]);
                        return collection;
                    }
                }
                catch (Exception ex)
                {
                    Logger.Debug(ex, "The certificate store {0} could not be read", location);
                }
                finally
                {
                    store.Close();
                }
            }

            Logger.Warn("The client certificate for syslog ({0}) was not found in the certificate stores.", thumbprint);
            return collection;
        }

        /// <summary>
        ///     Builds the RFC 5424 message: PRI VERSION TIMESTAMP HOSTNAME APP-NAME PROCID MSGID STRUCTURED-DATA MSG.
        ///     Failures are severity 4 (warning), the rest 6 (informational); the facility is 13 (log audit).
        /// </summary>
        public static string Format(IDictionary<string, object> e, string format)
        {
            var failure = Get(e, "event.outcome") == "failure";
            var priority = Facility * 8 + (failure ? 4 : 6);
            var timestamp = Get(e, "@timestamp");
            if (timestamp.Length == 0) timestamp = DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);

            var body = string.Equals(format, "cef", StringComparison.OrdinalIgnoreCase)
                ? Cef(e)
                : MiniJson.Write(e, false);

            return string.Format(CultureInfo.InvariantCulture, "<{0}>1 {1} {2} ButeoPDF {3} {4} - {5}", priority,
                timestamp, Token(Get(e, "host.name"), 255), Process.GetCurrentProcess().Id,
                Token(Get(e, "event.action"), 32), body);
        }

        // header fields of RFC 5424 are printable US-ASCII without spaces; "-" stands for an empty value
        private static string Token(string value, int max)
        {
            var clean = new string((value ?? "").Where(c => c > 32 && c < 127).ToArray());
            if (clean.Length == 0) return "-";
            return clean.Length > max ? clean.Substring(0, max) : clean;
        }

        private static string Get(IDictionary<string, object> e, string key)
        {
            return e.TryGetValue(key, out var value) && value != null
                ? Convert.ToString(value, CultureInfo.InvariantCulture)
                : "";
        }

        /// <summary>
        ///     CEF:Version|Device Vendor|Device Product|Device Version|Signature ID|Name|Severity|Extension
        /// </summary>
        internal static string Cef(IDictionary<string, object> e)
        {
            var action = Get(e, "event.action");
            var outcome = Get(e, "event.outcome");
            long time = 0;
            if (DateTimeOffset.TryParse(Get(e, "@timestamp"), CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal, out var parsed))
                time = parsed.ToUnixTimeMilliseconds();

            var pairs = new List<KeyValuePair<string, string>>();
            void Add(string key, string value)
            {
                if (!string.IsNullOrEmpty(value)) pairs.Add(new KeyValuePair<string, string>(key, value));
            }

            Add("rt", time.ToString(CultureInfo.InvariantCulture));
            Add("act", action);
            Add("outcome", outcome);
            Add("reason", Get(e, "event.reason"));
            Add("suser", Get(e, "user.name"));
            Add("suid", Get(e, "user.id"));
            Add("sntdom", Get(e, "user.domain"));
            Add("shost", Get(e, "host.name"));
            Add("fname", Get(e, "file.name"));
            Add("filePath", Get(e, "file.directory"));
            Add("fsize", Get(e, "file.size"));
            Add("fileHash", Get(e, "file.hash.sha256"));
            Add("externalId", Get(e, "buteopdf.record_id"));
            Add("cs1Label", "profile"); Add("cs1", Get(e, "buteopdf.profile"));
            Add("cs2Label", "destinationType"); Add("cs2", Get(e, "buteopdf.destination.type"));
            Add("cs3Label", "destinationAddress"); Add("cs3", Get(e, "buteopdf.destination.address"));
            Add("cs4Label", "reference"); Add("cs4", Get(e, "buteopdf.reference"));
            Add("cs5Label", "eventId"); Add("cs5", Get(e, "event.id"));
            Add("cs6Label", "checkpointHead"); Add("cs6", Get(e, "buteopdf.checkpoint.head"));

            // a label without a value is useless
            pairs = pairs.Where(p => !(p.Key.EndsWith("Label", StringComparison.Ordinal) &&
                                       !pairs.Any(q => q.Key == p.Key.Replace("Label", "")))).ToList();

            var extension = string.Join(" ", pairs.Select(p => p.Key + "=" + EscapeExtension(p.Value)));
            return "CEF:0|ButeoPDF|ButeoPDF|" + EscapeHeader(Get(e, "service.version")) + "|" + EscapeHeader(action) +
                   "|" + EscapeHeader(action + " " + outcome) + "|" + (outcome == "failure" ? 6 : 3) + "|" + extension;
        }

        private static string EscapeHeader(string value)
        {
            return (value ?? "").Replace("\\", "\\\\").Replace("|", "\\|").Replace("\r", " ").Replace("\n", " ");
        }

        private static string EscapeExtension(string value)
        {
            return (value ?? "").Replace("\\", "\\\\").Replace("=", "\\=").Replace("\r", " ").Replace("\n", " ");
        }
    }
}
