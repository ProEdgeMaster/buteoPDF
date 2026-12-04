using System;
using Microsoft.Win32;

namespace ButeoPDF.Utilities.DataStorage.Storage
{
    public class RegistryStorage : IStorage
    {
        private readonly RegistryHive _hive;
        private readonly string _baseKey;
        private Data _data;

        public RegistryStorage(RegistryHive hive, string baseKey)
        {
            _hive = hive;
            _baseKey = (baseKey ?? "").Trim('\\');
        }

        public bool ClearOnWrite { get; set; }

        public void SetData(Data data)
        {
            _data = data;
        }

        public void ReadData(string path)
        {
            if (_data == null)
                throw new InvalidOperationException("Data container has not been assigned.");

            var targetPath = CombineSubKey(_baseKey, path);
            using (var root = RegistryKey.OpenBaseKey(_hive, RegistryView.Default))
            using (var subKey = string.IsNullOrEmpty(targetPath) ? root : root.OpenSubKey(targetPath, writable: false))
            {
                if (subKey == null)
                    return;

                ReadSubKeyRecursive(subKey, "");
            }
        }

        public void WriteData(string path)
        {
            if (_data == null)
                throw new InvalidOperationException("Data container has not been assigned.");

            var targetPath = CombineSubKey(_baseKey, path);
            using (var root = RegistryKey.OpenBaseKey(_hive, RegistryView.Default))
            {
                if (ClearOnWrite && !string.IsNullOrEmpty(targetPath))
                {
                    root.DeleteSubKeyTree(targetPath, throwOnMissingSubKey: false);
                }

                foreach (var sec in _data.EnumerateSections())
                {
                    var fullKeyPath = CombineSubKey(targetPath, sec.Key);
                    using (var key = string.IsNullOrEmpty(fullKeyPath) ? root : root.CreateSubKey(fullKeyPath))
                    {
                        if (key == null)
                            continue;

                        foreach (var kvp in sec.Value)
                            key.SetValue(kvp.Key, kvp.Value ?? "", RegistryValueKind.String);
                    }
                }
            }
        }

        private void ReadSubKeyRecursive(RegistryKey key, string relativeSection)
        {
            foreach (var valueName in key.GetValueNames())
            {
                if (string.IsNullOrEmpty(valueName))
                    continue;

                var val = key.GetValue(valueName)?.ToString() ?? "";
                var fullPath = string.IsNullOrEmpty(relativeSection)
                    ? valueName
                    : relativeSection + "\\" + valueName;
                _data.SetValue(fullPath, val);
            }

            foreach (var subKeyName in key.GetSubKeyNames())
            {
                using (var child = key.OpenSubKey(subKeyName, writable: false))
                {
                    if (child == null)
                        continue;

                    var childSection = string.IsNullOrEmpty(relativeSection)
                        ? subKeyName
                        : relativeSection + "\\" + subKeyName;
                    ReadSubKeyRecursive(child, childSection);
                }
            }
        }

        private static string CombineSubKey(string a, string b)
        {
            var left = (a ?? "").Trim('\\');
            var right = (b ?? "").Trim('\\');
            if (string.IsNullOrEmpty(left))
                return right;
            if (string.IsNullOrEmpty(right))
                return left;
            return left + "\\" + right;
        }
    }
}
