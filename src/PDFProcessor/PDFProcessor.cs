using ButeoPDF.Core.Settings;
using ButeoPDF.Core.Settings.Enums;
using ButeoPDF.Utilities;
using iText.Kernel.Pdf;
using iText.Kernel.Pdf.Navigation;
using iText.Signatures;
using NLog;
using System;
using System.IO;
using System.Linq;
using System.Text;

namespace ButeoPDF.PDFProcessing
{
    public static class PDFProcessor
    {
        private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

        /// <summary>
        ///     Determine PDF-Version according to settings in conversion profile.
        /// </summary>
        /// <param name="profile">ConversionProfile</param>
        /// <returns>PDF Version as string, i.e. 1.6</returns>
        public static string DeterminePdfVersion(ConversionProfile profile)
        {
            var pdfVersion = "1.4";
            if (profile.PdfSettings.Security.Enabled &&
                (profile.PdfSettings.Security.EncryptionLevel == EncryptionLevel.Aes128Bit || profile.PdfSettings.Security.EncryptionLevel == EncryptionLevel.Aes256Bit))
                pdfVersion = "1.6";
            return pdfVersion;
        }

        /// <summary>
        ///     Determines number of pages in PDF file
        /// </summary>
        /// <param name="pdfFile">Full path to PDF file</param>
        /// <returns>Number of pages in pdf file</returns>
        public static int GetNumberOfPages(string pdfFile)
        {
            var pdfReader = new PdfDocument(new PdfReader(pdfFile));
            var numberOfPages = pdfReader.GetNumberOfPages();
            pdfReader.Close();
            return numberOfPages;
        }

        /// <summary>
        ///     Moves original file to preprocess file, which is the original file with an appended "_PrePdfProcessor.pdf".
        /// </summary>
        /// <param name="pdfFile">Full path to PDF file</param>
        /// <returns>Path to preprocess file</returns>
        public static string MoveFileToPreProcessFile(string pdfFile)
        {
            string preProcessFile;
            try
            {
                //create copy of original file
                preProcessFile = Path.ChangeExtension(pdfFile, "_PrePdfProcessor.pdf").Replace("._", "_");

                File.Move(pdfFile, preProcessFile);
            }
            catch (Exception ex)
            {
                Logger.Error(ex.GetType() + " while creating pdf preprocess file:" + Environment.NewLine + ex.Message);
                throw new ProcessingException(
                    ex.GetType() + " while creating pdf preprocess file:" + Environment.NewLine + ex.Message, 26101);
            }

            return preProcessFile;
        }

        /// <summary>
        ///     Check if processing is required.
        ///     Therefore the output format must be pdf and security or background page or signing must be enabled.
        ///     Furthermore PDF/A requires processing the metadata.
        /// </summary>
        /// <param name="profile">Profile with PDF settings</param>
        /// <returns>True if processing is required</returns>
        public static bool ProcessingRequired(ConversionProfile profile)
        {
            switch (profile.OutputFormat)
            {
                case OutputFormat.Pdf:
                case OutputFormat.PdfA1B:
                case OutputFormat.PdfA2B:
                case OutputFormat.PdfA3B:
                case OutputFormat.PdfImage32:
                case OutputFormat.PdfImage24:
                case OutputFormat.PdfImage8:
                case OutputFormat.PdfOCR32:
                case OutputFormat.PdfOCR24:
                case OutputFormat.PdfOCR8:
                case OutputFormat.PdfX:
                    return profile.PdfSettings.Security.Enabled
                           || profile.BackgroundPage.Enabled
                           || profile.OutputFormat == OutputFormat.PdfA2B
                           || profile.PdfSettings.Signature.Enabled
                           || profile.PdfSettings.AccessibleDocument
                           || (profile.RecordMetadata.Enabled && profile.RecordMetadata.WriteXmp);
            }

            return false;
        }

        /// <summary>
        ///     Process PDF with updating metadata (for PDF/A), Encryption, adding background and signing according to profile.
        /// </summary>
        /// <param name="pdfFile"></param>
        /// <param name="profile"></param>
        /// <param name="jobPasswords"></param>
        /// <param name="record">The record information for the XMP metadata, or null</param>
        public static void ProcessPDF(string pdfFile, ConversionProfile profile, JobPasswords jobPasswords,
            RecordXmpInfo record = null)
        {
            if (!ProcessingRequired(profile))
            {
                Logger.Debug("No processing required.");
                return;
            }

            Logger.Debug("Start processing of " + pdfFile);

            if (!File.Exists(pdfFile))
                throw new ProcessingException("File in PdfProcessor does not exist: " + pdfFile, 26100);

            try
            {
                DoProcessPDF(pdfFile, profile, jobPasswords, record);
            }
            catch (ProcessingException)
            {
                throw;
            }
            catch (Exception ex)
            {
                Logger.Error(ex.GetType() + " while processing file:" + pdfFile + Environment.NewLine + ex.Message);
                throw new ProcessingException(
                    ex.GetType() + " while processing file:" + pdfFile + Environment.NewLine + ex.Message, 26999);
            }
        }

        private static void AddEncryption(string preProcessFile, string pdfFile, ConversionProfile profile, JobPasswords jobPasswords)
        {
            if (!profile.PdfSettings.Security.Enabled)
                return;

            var docContext = OpenPdfDocument(preProcessFile, pdfFile, profile, jobPasswords);

            WritePdfDocument(docContext);
        }

        private static void AddAccessibility(string preProcessFile, string pdfFile, ConversionProfile profile, JobPasswords jobPasswords)
        {
            if (!profile.PdfSettings.AccessibleDocument)
                return;

            var docContext = OpenPdfDocument(preProcessFile, pdfFile, profile, jobPasswords);

            DocumentAccessibility.Apply(docContext.Document, profile);
            WritePdfDocument(docContext);
        }

        public static void AddBackground(string preProcessFile, string pdfFile, ConversionProfile profile, JobPasswords jobPasswords)
        {
            if (!profile.BackgroundPage.Enabled)
                return;

            var docContext = OpenPdfDocument(preProcessFile, pdfFile, profile, jobPasswords);

            BackgroundAdder.AddBackground(docContext.Document, profile);
            WritePdfDocument(docContext);
        }

        private static void ApplyEncryptionToWriterProperties(WriterProperties writerProperties, ConversionProfile profile, JobPasswords jobPasswords)
        {
            if (!profile.PdfSettings.Security.Enabled)
                return;

            Encrypter.SetEncryption(writerProperties, profile, jobPasswords);
        }

        /// <summary>
        ///     Adds the record information to the XMP metadata. This step never fails the job: if the metadata cannot be
        ///     written, or the result does not pass the checks, the file stays as it was.
        /// </summary>
        private static void AddRecordXmp(string preProcessFile, string pdfFile, ConversionProfile profile,
            JobPasswords jobPasswords, RecordXmpInfo record)
        {
            if (record == null || !profile.RecordMetadata.Enabled || !profile.RecordMetadata.WriteXmp)
                return;

            var applied = false;
            PdfDocument document = null;
            try
            {
                var docContext = OpenPdfDocument(preProcessFile, pdfFile, profile, jobPasswords);
                document = docContext.Document;
                applied = RecordXmp.Apply(document, profile, record);
                document.Close();
                document = null;

                if (applied)
                {
                    RecordXmp.VerifyOutput(pdfFile, preProcessFile, record.RecordId);
                    File.Copy(pdfFile, preProcessFile, true);
                    Logger.Debug("Record information added to the XMP metadata.");
                }
            }
            catch (Exception ex)
            {
                applied = false;
                Logger.Warn(ex, "The XMP metadata was not changed: " + ex.Message);
                try
                {
                    document?.Close();
                }
                catch
                {
                    // the file is discarded below
                }
            }
            finally
            {
                // not applied: the output written by this step is discarded, the file before it stays
                if (!applied)
                    try
                    {
                        if (File.Exists(pdfFile)) File.Delete(pdfFile);
                    }
                    catch (Exception ex)
                    {
                        Logger.Debug(ex, "The temporary output could not be deleted");
                    }
            }
        }

        private static void DoProcessPDF(string pdfFile, ConversionProfile profile, JobPasswords jobPasswords,
            RecordXmpInfo record)
        {
            string preProcessFile = null;
            try
            {
                preProcessFile = MoveFileToPreProcessFile(pdfFile);
                AddAccessibility(preProcessFile, pdfFile, profile, jobPasswords);
                AddRecordXmp(preProcessFile, pdfFile, profile, jobPasswords, record);
                AddEncryption(preProcessFile, pdfFile, profile, jobPasswords);
                AddBackground(preProcessFile, pdfFile, profile, jobPasswords);
                SignEncryptConvertAndWriteFile(preProcessFile, pdfFile, profile, jobPasswords);

                // The original file was moved to the preprocess file and only the steps above write the output again.
                // If none of them did (for example PDF/A without encryption, background or signature), restore it;
                // otherwise the finally block below would delete the only copy of the document.
                if (!File.Exists(pdfFile))
                    File.Copy(preProcessFile, pdfFile);
            }
            finally
            {
                //delete copy of original file
                if (!string.IsNullOrEmpty(preProcessFile))
                    if (File.Exists(preProcessFile))
                        File.Delete(preProcessFile);
            }
        }

        private static void DoSignEncryptAndConvertAndWritePdf(string preProcessFile, string pdfFile, ConversionProfile profile, JobPasswords jobPasswords)
        {
            var docContext = OpenPdfDocument(preProcessFile, pdfFile, profile, jobPasswords);
            SetStartPage(docContext.Document, profile);
            WritePdfDocument(docContext);
            SignPdf(docContext, profile, jobPasswords);
        }

        private static PdfReader GetReader(ConversionProfile profile, string sourceFile)
        {
            ReaderProperties readerProperties = new ReaderProperties();

            if (profile.PdfSettings.Security.Enabled)
            {
                readerProperties.SetPassword(Encoding.Default.GetBytes(profile.PdfSettings.Security.OwnerPassword));
            }
            return new PdfReader(sourceFile, readerProperties);
        }

        private static DocumentContext OpenPdfDocument(string preProcessFile, string pdfFile, ConversionProfile profile, JobPasswords jobPasswords)
        {
            DocumentContext documentContext;

            documentContext.OriginalFileName = preProcessFile;
            documentContext.TempFileName = pdfFile;

            var writerProperties = new WriterProperties();

            if (profile.PdfSettings.Security.Enabled)
            {
                try
                {
                    ApplyEncryptionToWriterProperties(writerProperties, profile, jobPasswords);
                    byte[] passwordBytes = Encoding.UTF8.GetBytes(jobPasswords.PdfOwnerPassword);
                    PdfReader pdfReader = new PdfReader(documentContext.OriginalFileName, new ReaderProperties().SetPassword(passwordBytes));
                    PdfWriter pdfWriter = new PdfWriter(documentContext.TempFileName, writerProperties);
                    documentContext.Document = new PdfDocument(pdfReader, pdfWriter);

                    return documentContext;
                }
                catch (Exception e)
                {
                    Logger.Trace(e.Message);
                    throw;
                }
            }
            else
            {
                try
                {
                    PdfReader pdfReader = new PdfReader(documentContext.OriginalFileName);
                    PdfWriter pdfWriter = new PdfWriter(documentContext.TempFileName, writerProperties);
                    documentContext.Document = new PdfDocument(pdfReader, pdfWriter);

                    return documentContext;
                }
                catch (Exception e)
                {
                    Logger.Trace(e.Message);
                    throw;
                }
            }
        }

        private static void SetStartPage(PdfDocument pdfDocument, ConversionProfile profile)
        {
            var pageIndex = profile.PdfSettings.ViewerStartsOnPage;
            // index gets limited to at least 1 and the number of documents
            pageIndex = Math.Max(1, Math.Min(pageIndex, pdfDocument.GetNumberOfPages()));

            var navigationPage = pdfDocument.GetPage(pageIndex);
            pdfDocument.GetCatalog().SetOpenAction(PdfExplicitDestination.CreateXYZ(navigationPage, 0, 0, 1));
        }

        private static void SignEncryptConvertAndWriteFile(string preProcessFile, string pdfFile, ConversionProfile profile, JobPasswords jobPasswords)
        {
            if (!profile.PdfSettings.Signature.Enabled)
                return;

            Logger.Debug("Start processing of " + pdfFile);

            // The signed output is written from the preprocess file; the output file itself does not exist yet when
            // signing is the only step (it was moved to the preprocess file).
            if (!File.Exists(preProcessFile))
            {
                throw new ProcessingException("_file in PdfProcessor does not exist: " + preProcessFile, 1);
            }

            const int retryCount = 5;
            var retryInterval = TimeSpan.FromMilliseconds(300);

            try
            {
                // Retry signing when a ProcessingException with the ErrorCode Signature_NoTimeServerConnection was thrown
                Retry.Do(
                         () => DoSignEncryptAndConvertAndWritePdf(preProcessFile, pdfFile, profile, jobPasswords),
                         retryInterval: retryInterval,
                         retryCount: retryCount,
                         retryCondition: ex => (ex as ProcessingException)?.ErrorCode == 1);
            }
            catch (AggregateException ex)
            {
                throw ex.InnerExceptions.First();
            }
            catch (ProcessingException)
            {
                throw;
            }
            catch (Exception ex)
            {
                Logger.Error(ex, ex.GetType() + " while processing file:" + pdfFile);
                throw new ProcessingException(
                    ex.GetType() + " while processing file:" + pdfFile + Environment.NewLine + ex.Message, 1);
            }
        }

        private static void SignPdf(DocumentContext docContext, ConversionProfile profile, JobPasswords jobPasswords)
        {
            if (!profile.PdfSettings.Signature.Enabled)
                return;

            ReaderProperties readerProperties = new ReaderProperties();

            if (profile.PdfSettings.Security.Enabled)
                readerProperties.SetPassword(Encoding.Default.GetBytes(profile.PdfSettings.Security.OwnerPassword));

            using (PdfReader pdfReader = GetReader(profile, docContext.OriginalFileName))
            using (PdfWriter pdfWriter = new PdfWriter(docContext.TempFileName))
            {
                var signer = new PdfSigner(pdfReader, pdfWriter, new StampingProperties().PreserveEncryption().UseAppendMode());
                try
                {
                    new Signer().SignPdfFile(signer, profile, jobPasswords);
                }
                catch (ProcessingException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    // An unexpected failure must never end with an unsigned or damaged file and no error.
                    Logger.Error(ex, "Unexpected error while signing the document.");
                    throw new ProcessingException(
                        ex.GetType() + " while signing:" + Environment.NewLine + ex.Message, 12999);
                }
                finally
                {
                    // Closing the document after a successful signature may fail harmlessly; it must not hide the result.
                    try
                    {
                        signer.GetDocument().Close();
                    }
                    catch (Exception ex)
                    {
                        Logger.Warn("Could not close the iText pdf document: " + ex);
                    }
                }
            }
        }

        private static void WritePdfDocument(DocumentContext context)
        {
            try
            {
                context.Document.Close();
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Exception while closing pdfDocument ");
                throw;
            }
            finally
            {
                File.Copy(context.TempFileName, context.OriginalFileName, true);
            }
        }

        public struct DocumentContext
        {
            public PdfDocument Document;
            public string OriginalFileName;
            public string TempFileName;
        }
    }
}