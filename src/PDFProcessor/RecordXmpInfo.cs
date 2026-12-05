namespace ButeoPDF.PDFProcessing
{
    /// <summary>
    ///     The record information that is written to the XMP metadata of the PDF (see <see cref="RecordXmp" />).
    /// </summary>
    public class RecordXmpInfo
    {
        /// <summary>Unique identifier of the record (GUID).</summary>
        public string RecordId { get; set; }

        /// <summary>Document type (for example "Ata", "Edital").</summary>
        public string RecordType { get; set; }

        /// <summary>Reference, such as the number of the process or of the registration.</summary>
        public string Reference { get; set; }

        /// <summary>Department (service) that produced the record.</summary>
        public string Department { get; set; }

        /// <summary>Classification code.</summary>
        public string Classification { get; set; }

        /// <summary>Access level.</summary>
        public string AccessLevel { get; set; }

        /// <summary>Language of the recognised text (Tesseract code, for example "por"); empty when no text was recognised.</summary>
        public string OcrLanguage { get; set; }

        /// <summary>Resolution (dpi) used for the text recognition; 0 when no text was recognised.</summary>
        public int OcrResolution { get; set; }
    }
}
