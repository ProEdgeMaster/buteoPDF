using System.Linq;
using System.Text.RegularExpressions;
using ButeoPDF.Core.Settings;
using ButeoPDF.Core.Settings.Enums;
using iText.Kernel.Pdf;
using NLog;

namespace ButeoPDF.PDFProcessing
{
    /// <summary>
    ///     Writes the document-level information that assistive technology needs: the language of the document and the
    ///     request to show the title (instead of the file name) in the viewer's title bar.
    /// </summary>
    /// <remarks>
    ///     This is a foundation for accessibility (PDF/UA, ISO 14289; WCAG 2.2 technique PDF16 and PDF18), not
    ///     conformance. A conforming PDF/UA document also needs a structure tree (tags), a reading order and alternative text,
    ///     which a document that is printed to the virtual printer does not have. The output is therefore never marked as
    ///     PDF/UA.
    /// </remarks>
    public static class DocumentAccessibility
    {
        private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

        private static readonly Regex LanguageTag = new Regex("^[A-Za-z]{2,3}(-[A-Za-z0-9]{2,8})*$");

        /// <summary>
        ///     Language of the document: the one set in the profile, or, for OCR formats, the (first) OCR language.
        ///     Nothing is guessed for other formats, because a wrong language makes screen readers mispronounce the text.
        /// </summary>
        public static string ResolveLanguage(ConversionProfile profile)
        {
            var explicitLanguage = profile.PdfSettings.DocumentLanguage?.Trim();
            if (!string.IsNullOrEmpty(explicitLanguage))
                return LanguageTag.IsMatch(explicitLanguage) ? explicitLanguage : null;

            switch (profile.OutputFormat)
            {
                case OutputFormat.PdfOCR8:
                case OutputFormat.PdfOCR24:
                case OutputFormat.PdfOCR32:
                    var first = (profile.OCRSettings.OCRLanguage ?? "").Split('+').FirstOrDefault()?.Trim();
                    return FromTesseractCode(first);
                default:
                    return null;
            }
        }

        /// <summary>
        ///     Language tag for a Tesseract language code, or null when it is not known.
        /// </summary>
        public static string FromTesseractCode(string code)
        {
            switch ((code ?? "").ToLowerInvariant())
            {
                case "por": return "pt-PT";
                case "eng": return "en";
                case "fra": return "fr";
                case "deu": return "de";
                case "spa": return "es";
                default: return null;
            }
        }

        public static void Apply(PdfDocument document, ConversionProfile profile)
        {
            var catalog = document.GetCatalog().GetPdfObject();

            var language = ResolveLanguage(profile);
            if (language != null)
                catalog.Put(PdfName.Lang, new PdfString(language));
            else
                Logger.Debug("No document language is set: none is defined in the profile and it cannot be derived.");

            var title = document.GetDocumentInfo().GetTitle();
            if (string.IsNullOrWhiteSpace(title))
            {
                Logger.Warn("The document has no title, so the viewer cannot be asked to show it.");
            }
            else
            {
                var viewerPreferences = catalog.GetAsDictionary(PdfName.ViewerPreferences) ?? new PdfDictionary();
                viewerPreferences.Put(PdfName.DisplayDocTitle, PdfBoolean.TRUE);
                catalog.Put(PdfName.ViewerPreferences, viewerPreferences);
            }

            catalog.SetModified();
        }
    }
}
