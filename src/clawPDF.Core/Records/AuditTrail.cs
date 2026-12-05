using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using NLog;

namespace ButeoPDF.Core.Records
{
    /// <summary>
    ///     Audit trail of the conversions: one JSON line per event in a monthly file (audit-YYYY-MM.jsonl). Every line
    ///     holds the hash of the previous line, so that a line that is changed, removed or inserted is detected by
    ///     <see cref="Verify" />. This makes the trail tamper evident, not tamper proof: protect the folder with
    ///     permissions that let users add to the files but not change them. It holds no document content and no passwords.
    /// </summary>
    public static class AuditTrail
    {
        public const string FirstHash = "0000000000000000000000000000000000000000000000000000000000000000";

        private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

        /// <summary>
        ///     The machine-wide folder (ProgramData\ButeoPDF) that the installer creates with its permissions: users can add
        ///     to the audit files but not change or delete them.
        /// </summary>
        public static string MachineFolder =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "ButeoPDF");

        /// <summary>
        ///     The audit folder when the profile does not name one: the machine-wide folder if the installer created it,
        ///     otherwise the folder ButeoPDF\Audit in the local application data of the user.
        /// </summary>
        public static string DefaultFolder
        {
            get
            {
                var machine = Path.Combine(MachineFolder, "Audit");
                return Directory.Exists(machine)
                    ? machine
                    : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ButeoPDF", "Audit");
            }
        }

        public static string FolderFor(string configuredFolder)
        {
            return string.IsNullOrWhiteSpace(configuredFolder)
                ? DefaultFolder
                : Environment.ExpandEnvironmentVariables(configuredFolder.Trim());
        }

        /// <summary>
        ///     Adds an event to the audit trail.
        /// </summary>
        /// <returns>The path of the audit file</returns>
        public static string Append(string folder, IDictionary<string, object> entry, DateTime utcNow)
        {
            return Append(folder, entry, utcNow, null);
        }

        /// <summary>
        ///     Adds an event to the audit trail. Before the first event of every day (and of every new monthly file) a
        ///     checkpoint event is written that holds the hash of the last line before it (for a new file, the last line of
        ///     the previous file). Sent to the SIEM, the checkpoints anchor the chain outside the computer, so that a file
        ///     that is deleted or written again is detected, and the chains of consecutive files are linked.
        /// </summary>
        /// <param name="written">If not null, receives the lines that were written, checkpoint included, as they are in the file</param>
        /// <returns>The path of the audit file</returns>
        public static string Append(string folder, IDictionary<string, object> entry, DateTime utcNow,
            IList<IDictionary<string, object>> written)
        {
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder,
                "audit-" + utcNow.ToString("yyyy-MM", CultureInfo.InvariantCulture) + ".jsonl");

            // the file is opened exclusively while the previous hash is read and the new line is written
            using (var stream = OpenAppendOnly(path))
            {
                string lastTimestamp;
                var previous = ReadLast(stream, out lastTimestamp);
                var today = utcNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                stream.Seek(0, SeekOrigin.End);

                if (lastTimestamp == null || !lastTimestamp.StartsWith(today, StringComparison.Ordinal))
                {
                    string source = null;
                    var head = stream.Length == 0 ? PreviousFileHead(folder, path, out source) : previous;
                    source = source ?? Path.GetFileName(path);
                    var checkpoint = new Dictionary<string, object>
                    {
                        {"@timestamp", entry.TryGetValue("@timestamp", out var stamp) ? stamp : utcNow.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture)},
                        {"event.id", Guid.NewGuid().ToString("D")},
                        {"event.kind", "event"},
                        {"event.category", "file"},
                        {"event.action", "checkpoint"},
                        {"event.name", "buteopdf.checkpoint"},
                        {"event.dataset", "buteopdf.audit"},
                        {"event.outcome", "success"},
                        {"service.name", "ButeoPDF"},
                        {"service.version", entry.TryGetValue("service.version", out var version) ? version : ""},
                        {"host.name", Environment.MachineName},
                        {"buteopdf.schema_version", SchemaVersion},
                        {"buteopdf.checkpoint.head", head},
                        {"buteopdf.checkpoint.source", source}
                    };
                    previous = WriteLine(stream, checkpoint, previous, written);
                }

                WriteLine(stream, entry, previous, written);
            }

            return path;
        }

        /// <summary>Version of the layout of the audit events. Changes only when fields are removed or change meaning.</summary>
        public const string SchemaVersion = "1.0";

        private static string WriteLine(FileStream stream, IDictionary<string, object> entry, string previous,
            IList<IDictionary<string, object>> written)
        {
            var line = new Dictionary<string, object>();
            foreach (var pair in entry) line[pair.Key] = pair.Value;
            line["prev"] = previous;
            line["hash"] = ComputeHash(line);

            var bytes = new UTF8Encoding(false).GetBytes(MiniJson.Write(line, false) + "\n");
            stream.Write(bytes, 0, bytes.Length);
            stream.Flush();
            written?.Add(line);
            return (string) line["hash"];
        }

        private static string PreviousFileHead(string folder, string currentPath, out string source)
        {
            source = null;
            try
            {
                var previousFile = Directory.GetFiles(folder, "audit-*.jsonl")
                    .Where(f => !string.Equals(f, currentPath, StringComparison.OrdinalIgnoreCase))
                    .OrderByDescending(f => f, StringComparer.OrdinalIgnoreCase)
                    .FirstOrDefault();
                if (previousFile == null) return FirstHash;

                source = Path.GetFileName(previousFile);
                using (var stream = new FileStream(previousFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    return ReadLast(stream, out _);
                }
            }
            catch (Exception ex)
            {
                Logger.Warn(ex, "The previous audit file could not be read for the checkpoint");
                return FirstHash;
            }
        }

        /// <summary>
        ///     Checks the chain of an audit file.
        /// </summary>
        /// <returns>The number of the first line that does not match (counting from 1), or 0 when the file is intact</returns>
        public static int Verify(string path)
        {
            var previous = FirstHash;
            var number = 0;
            foreach (var text in File.ReadAllLines(path, Encoding.UTF8))
            {
                if (string.IsNullOrWhiteSpace(text)) continue;
                number++;

                var hash = ExtractString(text, "hash");
                var prev = ExtractString(text, "prev");
                if (hash == null || prev != previous) return number;

                // the hash covers the line without the hash member, which is the last one
                var withoutHash = text.Substring(0, text.LastIndexOf(",\"hash\":", StringComparison.Ordinal)) + "}";
                if (!string.Equals(Sha256(withoutHash), hash, StringComparison.Ordinal)) return number;

                previous = hash;
            }

            return 0;
        }

        private static string ComputeHash(IDictionary<string, object> lineWithoutHash)
        {
            var copy = new Dictionary<string, object>();
            foreach (var pair in lineWithoutHash)
                if (pair.Key != "hash")
                    copy[pair.Key] = pair.Value;
            return Sha256(MiniJson.Write(copy, false));
        }

        private static string Sha256(string text)
        {
            using (var sha = SHA256.Create())
            {
                return Hex(sha.ComputeHash(new UTF8Encoding(false).GetBytes(text)));
            }
        }

        public static string Hex(byte[] bytes)
        {
            var sb = new StringBuilder(bytes.Length * 2);
            foreach (var b in bytes) sb.Append(b.ToString("x2", CultureInfo.InvariantCulture));
            return sb.ToString();
        }

        /// <summary>
        ///     Opens an audit file for reading and appending only (no right to overwrite or truncate), so that the folder can
        ///     be protected with permissions that let users add to the files but not change them.
        /// </summary>
        private static FileStream OpenAppendOnly(string path)
        {
            for (var attempt = 0;; attempt++)
                try
                {
                    return new FileStream(path, FileMode.OpenOrCreate, FileSystemRights.ReadData | FileSystemRights.AppendData,
                        FileShare.None, 4096, FileOptions.WriteThrough);
                }
                catch (IOException) when (attempt < 50)
                {
                    Thread.Sleep(100);
                }
        }

        internal static FileStream OpenExclusive(string path)
        {
            for (var attempt = 0;; attempt++)
                try
                {
                    return new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
                }
                catch (IOException) when (attempt < 50)
                {
                    Thread.Sleep(100);
                }
        }

        private static string ReadLast(FileStream stream, out string timestamp)
        {
            timestamp = null;
            if (stream.Length == 0) return FirstHash;

            var length = (int) Math.Min(stream.Length, 16384);
            var buffer = new byte[length];
            stream.Seek(-length, SeekOrigin.End);
            var read = stream.Read(buffer, 0, length);
            var tail = Encoding.UTF8.GetString(buffer, 0, read).TrimEnd('\r', '\n');
            var lastLine = tail.Substring(tail.LastIndexOf('\n') + 1);
            var hash = ExtractString(lastLine, "hash");
            timestamp = ExtractString(lastLine, "@timestamp");
            if (hash == null)
                Logger.Warn("The last line of the audit file could not be read; the chain starts again.");
            return hash ?? FirstHash;
        }

        private static string ExtractString(string json, string key)
        {
            var marker = "\"" + key + "\":\"";
            var index = json.LastIndexOf(marker, StringComparison.Ordinal);
            if (index < 0) return null;
            index += marker.Length;
            var end = json.IndexOf('"', index);
            return end < 0 ? null : json.Substring(index, end - index);
        }
    }
}
