using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace ButeoPDF.Core.Records
{
    /// <summary>
    ///     Minimal JSON writer for the record metadata and the audit trail (dictionaries, lists, strings, numbers and
    ///     booleans). The key order is the insertion order, so the output is stable.
    /// </summary>
    internal static class MiniJson
    {
        public static string Write(object value, bool indented)
        {
            var sb = new StringBuilder();
            WriteValue(sb, value, indented, 0);
            return sb.ToString();
        }

        private static void WriteValue(StringBuilder sb, object value, bool indented, int level)
        {
            switch (value)
            {
                case null:
                    sb.Append("null");
                    break;
                case string s:
                    WriteString(sb, s);
                    break;
                case bool b:
                    sb.Append(b ? "true" : "false");
                    break;
                case int _:
                case long _:
                    sb.Append(Convert.ToString(value, CultureInfo.InvariantCulture));
                    break;
                case IDictionary<string, object> dictionary:
                    WriteObject(sb, dictionary, indented, level);
                    break;
                case IEnumerable list:
                    WriteArray(sb, list, indented, level);
                    break;
                default:
                    WriteString(sb, Convert.ToString(value, CultureInfo.InvariantCulture));
                    break;
            }
        }

        private static void WriteObject(StringBuilder sb, IDictionary<string, object> dictionary, bool indented, int level)
        {
            if (dictionary.Count == 0)
            {
                sb.Append("{}");
                return;
            }

            sb.Append('{');
            var first = true;
            foreach (var pair in dictionary)
            {
                if (!first) sb.Append(',');
                first = false;
                NewLine(sb, indented, level + 1);
                WriteString(sb, pair.Key);
                sb.Append(indented ? ": " : ":");
                WriteValue(sb, pair.Value, indented, level + 1);
            }

            NewLine(sb, indented, level);
            sb.Append('}');
        }

        private static void WriteArray(StringBuilder sb, IEnumerable list, bool indented, int level)
        {
            var any = false;
            sb.Append('[');
            foreach (var item in list)
            {
                if (any) sb.Append(',');
                any = true;
                NewLine(sb, indented, level + 1);
                WriteValue(sb, item, indented, level + 1);
            }

            if (any) NewLine(sb, indented, level);
            sb.Append(']');
        }

        private static void NewLine(StringBuilder sb, bool indented, int level)
        {
            if (!indented) return;
            sb.Append('\n').Append(' ', level * 2);
        }

        private static void WriteString(StringBuilder sb, string value)
        {
            sb.Append('"');
            foreach (var c in value)
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < ' ')
                            sb.Append("\\u").Append(((int) c).ToString("x4", CultureInfo.InvariantCulture));
                        else
                            sb.Append(c);
                        break;
                }

            sb.Append('"');
        }
    }
}
