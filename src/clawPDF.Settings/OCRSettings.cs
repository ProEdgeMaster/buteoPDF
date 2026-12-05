using System.Globalization;
using System.Text;
using ButeoPDF.Utilities.DataStorage;

// Custom Code starts here
// START_CUSTOM_SECTION:INCLUDES

// END_CUSTOM_SECTION:INCLUDES
// Custom Code ends here. Do not edit below

// ! This file is generated automatically.
// ! Do not edit it outside the sections for custom code.
// ! These changes will be deleted during the next generation run

namespace ButeoPDF.Core.Settings
{
    /// <summary>
    ///     Settings for the OCRSettings
    /// </summary>
    public class OCRSettings
    {
        public OCRSettings()
        {
            Init();
        }

        /// <summary>
        ///     Settings for OCRLanguage
        /// </summary>
        public string OCRLanguage { get; set; }

        /// <summary>
        ///     Resolution (dpi) at which pages are rendered before text recognition
        /// </summary>
        public int OCRResolution { get; set; }

        /// <summary>
        ///     Value of <see cref="OCRResolution" /> that means "measure the resolution of the scanned pages".
        /// </summary>
        public const int AutomaticResolution = 0;

        public const int MinResolution = 100;
        public const int MaxResolution = 1200;

        /// <summary>
        ///     Resolution limited to the supported range. Zero or a negative value means automatic.
        /// </summary>
        public static int NormalizeResolution(int value)
        {
            if (value <= 0) return AutomaticResolution;
            if (value < MinResolution) return MinResolution;
            if (value > MaxResolution) return MaxResolution;
            return value;
        }

        /// <summary>
        ///     Text of the resolution for display: "Auto" or the number of dpi.
        /// </summary>
        public static string ResolutionToText(int value)
        {
            return NormalizeResolution(value) == AutomaticResolution
                ? "Auto"
                : NormalizeResolution(value).ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>
        ///     Resolution from user text: "Auto" (or anything that is not a number) is automatic.
        /// </summary>
        public static int ResolutionFromText(string text)
        {
            return int.TryParse(text?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var dpi)
                ? NormalizeResolution(dpi)
                : AutomaticResolution;
        }

        private void Init()
        {
            OCRLanguage = "por";
            OCRResolution = AutomaticResolution;
        }

        public void ReadValues(Data data, string path)
        {
            try
            {
                OCRLanguage = data.GetValue(@"" + path + @"OCRLanguage").ToString();
            }
            catch
            {
                OCRLanguage = "por";
            }

            try
            {
                OCRResolution = NormalizeResolution(int.Parse(data.GetValue(@"" + path + @"OCRResolution").ToString(),
                    CultureInfo.InvariantCulture));
            }
            catch
            {
                OCRResolution = AutomaticResolution;
            }
        }

        public void StoreValues(Data data, string path)
        {
            data.SetValue(@"" + path + @"OCRLanguage", OCRLanguage.ToString(CultureInfo.InvariantCulture));
            data.SetValue(@"" + path + @"OCRResolution", OCRResolution.ToString(CultureInfo.InvariantCulture));
        }

        public OCRSettings Copy()
        {
            var copy = new OCRSettings();

            copy.OCRLanguage = OCRLanguage;
            copy.OCRResolution = OCRResolution;

            return copy;
        }

        public override bool Equals(object o)
        {
            if (!(o is OCRSettings)) return false;
            var v = o as OCRSettings;

            if (!OCRLanguage.Equals(v.OCRLanguage)) return false;
            if (OCRResolution != v.OCRResolution) return false;

            return true;
        }

        public override string ToString()
        {
            var sb = new StringBuilder();

            sb.AppendLine("OCRLanguage=" + OCRLanguage);
            sb.AppendLine("OCRResolution=" + OCRResolution);

            return sb.ToString();
        }

        public override int GetHashCode()
        {
            // ReSharper disable once BaseObjectGetHashCodeCallInGetHashCode
            return base.GetHashCode();
        }

        // Custom Code starts here
        // START_CUSTOM_SECTION:GENERAL
        // END_CUSTOM_SECTION:GENERAL
        // Custom Code ends here. Do not edit below
    }
}