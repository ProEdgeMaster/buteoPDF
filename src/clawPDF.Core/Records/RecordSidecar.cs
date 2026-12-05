using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using ButeoPDF.Core.Jobs;
using ButeoPDF.Core.Settings;
using ButeoPDF.Core.Settings.Enums;
using ButeoPDF.PDFProcessing;
using NLog;

namespace ButeoPDF.Core.Records
{
    /// <summary>
    ///     Builds and writes the metadata file (sidecar) of a record: a JSON file next to the output, with the minimum
    ///     metadata of ISO 23081-1 (identity, description, use, integrity, event history) and a Dublin Core summary.
    /// </summary>
    /// <remarks>
    ///     The layout is ButeoPDF's own, designed so that it can be mapped to the metadata of a records system
    ///     (for example MoReq2010 or ISO 16175 compliant systems); it is not the MoReq2010 export format.
    /// </remarks>
    public static class RecordSidecar
    {
        public const string Schema = "ButeoPDF.RecordMetadata/1";
        public const string FileSuffix = ".metadata.json";

        private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

        public static string PathFor(string firstOutputFile)
        {
            return Path.Combine(Path.GetDirectoryName(firstOutputFile) ?? "",
                Path.GetFileNameWithoutExtension(firstOutputFile) + FileSuffix);
        }

        public static IDictionary<string, object> Build(IJob job, string recordId, DateTime utcNow)
        {
            var metadata = job.JobInfo.Metadata;
            var profile = job.Profile;
            var files = job.OutputFiles.Where(f => !f.EndsWith(FileSuffix, StringComparison.OrdinalIgnoreCase)).ToList();
            var first = files[0];
            var language = DocumentAccessibility.ResolveLanguage(profile);
            var when = utcNow.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);

            var fileEntries = new List<object>();
            long totalBytes = 0;
            foreach (var file in files)
            {
                var info = new FileInfo(file);
                totalBytes += info.Length;
                fileEntries.Add(new Dictionary<string, object>
                {
                    {"name", Path.GetFileName(file)},
                    {"sizeBytes", info.Length},
                    {"sha256", Hash(file)}
                });
            }

            var identity = new Dictionary<string, object>
            {
                {"recordId", recordId},
                {"reference", metadata.Reference ?? ""},
                {"title", metadata.Title ?? ""},
                {"recordType", metadata.RecordType ?? ""}
            };

            var description = new Dictionary<string, object>
            {
                {"creator", metadata.Author ?? ""},
                {"department", metadata.Department ?? ""},
                {"subject", metadata.Subject ?? ""},
                {"keywords", metadata.Keywords ?? ""},
                {"language", language ?? ""},
                {"format", FormatOf(profile.OutputFormat)},
                {"mimeType", MimeOf(first)},
                {"pages", PageCount(first)}
            };

            var use = new Dictionary<string, object>
            {
                {"classification", metadata.Classification ?? ""},
                {"accessLevel", metadata.AccessLevel ?? ""}
            };

            var captureAgent = new Dictionary<string, object>
            {
                {"user", Environment.UserDomainName + "\\" + Environment.UserName},
                {"machine", Environment.MachineName},
                {"software", metadata.Producer}
            };

            var events = new List<object>
            {
                new Dictionary<string, object>
                {
                    {"event", "capture"},
                    {"dateTime", when},
                    {"agent", captureAgent},
                    {"outcome", "success"},
                    {"detail", new Dictionary<string, object>
                    {
                        {"profile", profile.Name ?? ""},
                        {"sourceDocument", metadata.PrintJobName ?? ""}
                    }}
                }
            };

            if (IsOcr(profile.OutputFormat))
                events.Add(new Dictionary<string, object>
                {
                    {"event", "text recognition"},
                    {"dateTime", when},
                    {"agent", captureAgent},
                    {"outcome", "success"},
                    {"detail", new Dictionary<string, object>
                    {
                        {"engine", "Tesseract (Ghostscript)"},
                        {"language", profile.OCRSettings.OCRLanguage ?? ""},
                        {"resolution", job.JobInfo.Metadata.OcrResolution > 0
                            ? job.JobInfo.Metadata.OcrResolution.ToString(CultureInfo.InvariantCulture)
                            : OCRSettings.ResolutionToText(profile.OCRSettings.OCRResolution)}
                    }}
                });

            return new Dictionary<string, object>
            {
                {"schema", Schema},
                {"identity", identity},
                {"description", description},
                {"use", use},
                {"integrity", new Dictionary<string, object>
                {
                    {"algorithm", "SHA-256"},
                    {"files", fileEntries},
                    {"totalSizeBytes", totalBytes}
                }},
                {"eventHistory", events},
                {"dublinCore", new Dictionary<string, object>
                {
                    {"dc:identifier", recordId},
                    {"dc:title", metadata.Title ?? ""},
                    {"dc:creator", metadata.Author ?? ""},
                    {"dc:subject", metadata.Subject ?? ""},
                    {"dc:date", when},
                    {"dc:type", metadata.RecordType ?? ""},
                    {"dc:format", MimeOf(first)},
                    {"dc:language", language ?? ""},
                    {"dc:relation", metadata.Reference ?? ""}
                }}
            };
        }

        public static string Write(IJob job, string recordId, DateTime utcNow)
        {
            var path = PathFor(job.OutputFiles.First(f => !f.EndsWith(FileSuffix, StringComparison.OrdinalIgnoreCase)));
            var json = MiniJson.Write(Build(job, recordId, utcNow), true) + "\n";
            File.WriteAllText(path, json, new UTF8Encoding(false));
            return path;
        }

        public static string Hash(string file)
        {
            using (var stream = File.OpenRead(file))
            using (var sha = SHA256.Create())
            {
                return AuditTrail.Hex(sha.ComputeHash(stream));
            }
        }

        private static bool IsOcr(OutputFormat format)
        {
            return format == OutputFormat.PdfOCR8 || format == OutputFormat.PdfOCR24 ||
                   format == OutputFormat.PdfOCR32 || format == OutputFormat.OCRTxt;
        }

        private static string FormatOf(OutputFormat format)
        {
            switch (format)
            {
                case OutputFormat.PdfA1B: return "PDF/A-1b";
                case OutputFormat.PdfA2B: return "PDF/A-2b";
                case OutputFormat.PdfA3B: return "PDF/A-3b";
                case OutputFormat.PdfX: return "PDF/X";
                default: return format.ToString();
            }
        }

        private static string MimeOf(string file)
        {
            switch ((Path.GetExtension(file) ?? "").ToLowerInvariant())
            {
                case ".pdf": return "application/pdf";
                case ".txt": return "text/plain";
                case ".png": return "image/png";
                case ".jpg":
                case ".jpeg": return "image/jpeg";
                case ".tif":
                case ".tiff": return "image/tiff";
                case ".svg": return "image/svg+xml";
                default: return "application/octet-stream";
            }
        }

        private static int PageCount(string file)
        {
            if (!file.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase)) return 0;
            try
            {
                return PDFProcessor.GetNumberOfPages(file);
            }
            catch (Exception ex)
            {
                Logger.Debug(ex, "The number of pages could not be read (encrypted file?)");
                return 0;
            }
        }
    }
}
