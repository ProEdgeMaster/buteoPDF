using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

namespace ButeoPDF.Utilities.DataStorage
{
    /// <summary>
    ///     Clean-room hierarchical key/value data container compatible with ButeoPDF settings and INF/INI files.
    /// </summary>
    public class Data
    {
        private const string DpapiPrefix = "dpapi:";
        private static readonly byte[] DpapiEntropy = Encoding.UTF8.GetBytes("ButeoPDF.DataStorage.v1");

        private readonly List<string> _sectionOrder = new List<string>();
        private readonly Dictionary<string, Dictionary<string, string>> _sections =
            new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);

        public static Data CreateDataStorage()
        {
            return new Data();
        }

        public void Clear()
        {
            _sections.Clear();
            _sectionOrder.Clear();
        }

        public string GetValue(string path)
        {
            if (string.IsNullOrEmpty(path))
                return "";

            SplitPath(path, out var section, out var key);
            if (_sections.TryGetValue(section, out var values) && values.TryGetValue(key, out var val))
                return val ?? "";

            return "";
        }

        public void SetValue(string path, string value)
        {
            if (string.IsNullOrEmpty(path))
                return;

            SplitPath(path, out var section, out var key);
            if (string.IsNullOrEmpty(key))
                return;

            if (!_sections.TryGetValue(section, out var values))
            {
                values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                _sections[section] = values;
                _sectionOrder.Add(section);
            }

            values[key] = value ?? "";
        }

        public void RemoveValue(string path)
        {
            if (string.IsNullOrEmpty(path))
                return;

            SplitPath(path, out var section, out var key);
            if (_sections.TryGetValue(section, out var values))
                values.Remove(key);
        }

        public IList<string> GetSections()
        {
            var result = new List<string>();
            foreach (var sec in _sectionOrder)
            {
                if (!string.IsNullOrEmpty(sec) && _sections.ContainsKey(sec))
                    result.Add(sec + "\\");
            }
            return result;
        }

        public IDictionary<string, string> GetValues(string sectionPath)
        {
            var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var normalized = NormalizeSection(sectionPath);

            if (_sections.TryGetValue(normalized, out var directValues))
            {
                foreach (var kvp in directValues)
                    result[kvp.Key] = kvp.Value;
            }

            var prefix = string.IsNullOrEmpty(normalized) ? "" : normalized + "\\";
            if (!string.IsNullOrEmpty(prefix))
            {
                foreach (var sec in _sectionOrder)
                {
                    if (sec.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && _sections.TryGetValue(sec, out var nestedValues))
                    {
                        var relSec = sec.Substring(prefix.Length);
                        foreach (var kvp in nestedValues)
                            result[relSec + "\\" + kvp.Key] = kvp.Value;
                    }
                }
            }

            return result;
        }

        public void RemoveSection(string sectionPath)
        {
            var normalized = NormalizeSection(sectionPath);
            var prefix = normalized + "\\";

            var toRemove = new List<string>();
            foreach (var sec in _sectionOrder)
            {
                if (string.Equals(sec, normalized, StringComparison.OrdinalIgnoreCase) ||
                    (!string.IsNullOrEmpty(normalized) && sec.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
                {
                    toRemove.Add(sec);
                }
            }

            foreach (var sec in toRemove)
            {
                _sections.Remove(sec);
                _sectionOrder.RemoveAll(s => string.Equals(s, sec, StringComparison.OrdinalIgnoreCase));
            }
        }

        internal IEnumerable<KeyValuePair<string, Dictionary<string, string>>> EnumerateSections()
        {
            foreach (var sec in _sectionOrder)
            {
                if (_sections.TryGetValue(sec, out var values) && values.Count > 0)
                    yield return new KeyValuePair<string, Dictionary<string, string>>(sec, values);
            }
        }

        public static string EscapeString(string value)
        {
            if (string.IsNullOrEmpty(value))
                return "";

            var sb = new StringBuilder(value.Length + 8);
            foreach (var ch in value)
            {
                switch (ch)
                {
                    case '\\':
                        sb.Append("\\\\");
                        break;
                    case '\r':
                        sb.Append("\\r");
                        break;
                    case '\n':
                        sb.Append("\\n");
                        break;
                    case '\t':
                        sb.Append("\\t");
                        break;
                    case '\0':
                        sb.Append("\\0");
                        break;
                    default:
                        sb.Append(ch);
                        break;
                }
            }
            return sb.ToString();
        }

        public static string UnescapeString(string value)
        {
            if (string.IsNullOrEmpty(value))
                return "";

            var sb = new StringBuilder(value.Length);
            for (var i = 0; i < value.Length; i++)
            {
                var ch = value[i];
                if (ch == '\\' && i + 1 < value.Length)
                {
                    var next = value[i + 1];
                    switch (next)
                    {
                        case '\\':
                            sb.Append('\\');
                            i++;
                            continue;
                        case 'r':
                            sb.Append('\r');
                            i++;
                            continue;
                        case 'n':
                            sb.Append('\n');
                            i++;
                            continue;
                        case 't':
                            sb.Append('\t');
                            i++;
                            continue;
                        case '0':
                            sb.Append('\0');
                            i++;
                            continue;
                    }
                }
                sb.Append(ch);
            }
            return sb.ToString();
        }

        internal static bool IsEncryptedValue(string value)
        {
            return !string.IsNullOrEmpty(value) && value.StartsWith(DpapiPrefix, StringComparison.Ordinal);
        }

        public static string Encrypt(string plainText)
        {
            if (string.IsNullOrEmpty(plainText))
                return "";

            var bytes = Encoding.UTF8.GetBytes(plainText);
            var encrypted = ProtectedData.Protect(bytes, DpapiEntropy, DataProtectionScope.CurrentUser);
            return DpapiPrefix + Convert.ToBase64String(encrypted);
        }

        public static string Decrypt(string cipherText)
        {
            if (string.IsNullOrEmpty(cipherText))
                return "";

            if (cipherText.StartsWith(DpapiPrefix, StringComparison.Ordinal))
            {
                var raw = Convert.FromBase64String(cipherText.Substring(DpapiPrefix.Length));
                var decrypted = ProtectedData.Unprotect(raw, DpapiEntropy, DataProtectionScope.CurrentUser);
                return Encoding.UTF8.GetString(decrypted);
            }

            return "";
        }

        private static string NormalizeSection(string sectionPath)
        {
            if (string.IsNullOrEmpty(sectionPath))
                return "";
            return sectionPath.Trim('\\');
        }

        private static void SplitPath(string path, out string section, out string key)
        {
            var trimmed = path.TrimStart('\\');
            var lastSep = trimmed.LastIndexOf('\\');
            if (lastSep < 0)
            {
                section = "";
                key = trimmed;
            }
            else
            {
                section = trimmed.Substring(0, lastSep).Trim('\\');
                key = trimmed.Substring(lastSep + 1);
            }
        }
    }
}
