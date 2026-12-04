namespace ButeoPDF.Shared.DynamicTranslator
{
    public class Language
    {
        public string FileName { get; set; } = "";
        public string CommonName { get; set; } = "";
        public string Iso2 { get; set; } = "";
        public string NativeName { get; set; } = "";

        public override string ToString()
        {
            return !string.IsNullOrEmpty(CommonName) ? CommonName : FileName;
        }
    }
}
