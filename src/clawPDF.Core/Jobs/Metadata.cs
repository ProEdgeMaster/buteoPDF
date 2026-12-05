using ButeoPDF.Utilities;

namespace ButeoPDF.Core.Jobs
{
    /// <summary>
    ///     The Metadata class holds information about the printed document
    /// </summary>
    public class Metadata
    {
        private readonly IAssemblyHelper _assemblyHelper;

        public Metadata(IAssemblyHelper assemblyHelper = null)
        {
            _assemblyHelper = assemblyHelper ?? new AssemblyHelper();
        }

        /// <summary>
        ///     Title from PrintJob
        /// </summary>
        public string PrintJobName { get; set; }

        /// <summary>
        ///     Title of the document
        /// </summary>
        public string Title { get; set; }

        /// <summary>
        ///     Author from PrintJob
        /// </summary>
        public string PrintJobAuthor { get; set; }

        /// <summary>
        ///     Name of the Author
        /// </summary>
        public string Author { get; set; }

        /// <summary>
        ///     Subject of the document
        /// </summary>
        public string Subject { get; set; }

        /// <summary>
        ///     Keywords that describe the document
        /// </summary>
        public string Keywords { get; set; }

        /// <summary>
        ///     Type of the document (record metadata)
        /// </summary>
        public string RecordType { get; set; }

        /// <summary>
        ///     Reference of the document: process or registration number (record metadata)
        /// </summary>
        public string Reference { get; set; }

        /// <summary>
        ///     Department or service that produced the document (record metadata)
        /// </summary>
        public string Department { get; set; }

        /// <summary>
        ///     Classification code of the document (record metadata)
        /// </summary>
        public string Classification { get; set; }

        /// <summary>
        ///     Access level of the document (record metadata)
        /// </summary>
        public string AccessLevel { get; set; }

        /// <summary>
        ///     Identifier of the record, created when the record metadata is written. It correlates the metadata file and
        ///     the audit events.
        /// </summary>
        public string RecordId { get; set; }

        /// <summary>
        ///     Resolution (dpi) actually used for the text recognition (also when it was measured automatically). 0 if no text
        ///     was recognised.
        /// </summary>
        public int OcrResolution { get; set; }

        /// <summary>
        ///     Language used for the text recognition. Empty if no text was recognised.
        /// </summary>
        public string OcrLanguage { get; set; }

        /// <summary>
        ///     True when the conversion was entered in the audit trail as successful.
        /// </summary>
        public bool ConversionAudited { get; set; }

        /// <summary>
        ///     Name of the application that produced the document
        /// </summary>
        public string Producer => "ButeoPDF " + _assemblyHelper.GetCurrentAssemblyVersion();

        /// <summary>
        ///     Create an exact copy of this object. Changes to the copy will not affect the original and vice versa
        /// </summary>
        /// <returns>An exact copy of the object</returns>
        public Metadata Copy()
        {
            var metadata = new Metadata
            {
                PrintJobName = PrintJobName,
                Title = Title,
                Author = Author,
                PrintJobAuthor = PrintJobAuthor,
                Subject = Subject,
                Keywords = Keywords,
                RecordType = RecordType,
                Reference = Reference,
                Department = Department,
                Classification = Classification,
                AccessLevel = AccessLevel,
                RecordId = RecordId,
                OcrResolution = OcrResolution,
                OcrLanguage = OcrLanguage,
                ConversionAudited = ConversionAudited
            };

            return metadata;
        }
    }
}
