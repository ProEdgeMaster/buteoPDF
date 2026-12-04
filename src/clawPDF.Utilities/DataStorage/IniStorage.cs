using System;
using System.IO;
using System.Text;

namespace ButeoPDF.Utilities.DataStorage.Storage
{
    public class IniStorage : IStorage
    {
        private readonly Encoding _encoding;
        private Data _data;

        public IniStorage() : this(Encoding.UTF8)
        {
        }

        public IniStorage(Encoding encoding)
        {
            _encoding = encoding ?? Encoding.UTF8;
        }

        public void SetData(Data data)
        {
            _data = data;
        }

        public void ReadData(string path)
        {
            if (_data == null)
                throw new InvalidOperationException("Data container has not been assigned.");
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
                return;

            var currentSection = "";
            using (var reader = new StreamReader(path, _encoding, detectEncodingFromByteOrderMarks: true))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    var trimmed = line.Trim();
                    if (trimmed.Length == 0 || trimmed[0] == ';' || trimmed[0] == '#')
                        continue;

                    if (trimmed[0] == '[' && trimmed[trimmed.Length - 1] == ']')
                    {
                        currentSection = trimmed.Substring(1, trimmed.Length - 2).Trim();
                        continue;
                    }

                    var eqIdx = line.IndexOf('=');
                    if (eqIdx <= 0)
                        continue;

                    var key = line.Substring(0, eqIdx).Trim();
                    var val = line.Substring(eqIdx + 1);
                    var fullPath = string.IsNullOrEmpty(currentSection) ? key : currentSection + "\\" + key;
                    _data.SetValue(fullPath, val);
                }
            }
        }

        public void WriteData(string path)
        {
            if (_data == null)
                throw new InvalidOperationException("Data container has not been assigned.");
            if (string.IsNullOrEmpty(path))
                throw new ArgumentException("File path must not be empty.", nameof(path));

            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            // write to a temporary file first: a crash in the middle must not destroy the existing file
            var tempPath = path + ".tmp";
            using (var writer = new StreamWriter(tempPath, false, _encoding))
            {
                var firstSection = true;
                foreach (var sec in _data.EnumerateSections())
                {
                    if (!firstSection)
                        writer.WriteLine();
                    firstSection = false;

                    if (!string.IsNullOrEmpty(sec.Key))
                        writer.WriteLine("[" + sec.Key + "]");

                    foreach (var kvp in sec.Value)
                    {
                        var val = Data.IsEncryptedValue(kvp.Value) ? "" : kvp.Value;
                        writer.WriteLine(kvp.Key + "=" + val);
                    }
                }
            }

            if (File.Exists(path))
                File.Replace(tempPath, path, null);
            else
                File.Move(tempPath, path);
        }
    }
}
