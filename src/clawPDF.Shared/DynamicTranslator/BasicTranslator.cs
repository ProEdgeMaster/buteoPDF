using System.IO;
using System.Text;
using pdfforge.DataStorage;
using pdfforge.DataStorage.Storage;

namespace pdfforge.DynamicTranslator
{
    public class BasicTranslator : Translator
    {
        public BasicTranslator(string name, Data data)
            : base(data)
        {
            Name = name ?? "";
        }

        public BasicTranslator(string translationFile)
            : base(LoadFromFile(translationFile))
        {
            Name = !string.IsNullOrEmpty(translationFile)
                ? Path.GetFileNameWithoutExtension(translationFile)
                : "";
        }

        public string Name { get; }

        private static Data LoadFromFile(string translationFile)
        {
            var data = Data.CreateDataStorage();
            if (!string.IsNullOrEmpty(translationFile) && File.Exists(translationFile))
            {
                var ini = new IniStorage(Encoding.UTF8);
                ini.SetData(data);
                ini.ReadData(translationFile);
            }
            return data;
        }
    }
}
