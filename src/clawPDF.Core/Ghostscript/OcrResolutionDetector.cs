using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using NLog;

namespace ButeoPDF.Core.Ghostscript
{
    /// <summary>
    ///     Finds the native resolution of the scanned pages in a print job, so that the OCR renders the pages at the
    ///     resolution they were digitized at (neither throwing away detail nor inflating the file).
    /// </summary>
    /// <remarks>
    ///     A short Ghostscript pass with no output device redefines the PostScript image operators to log each large
    ///     image's resolution (pixels per inch of the page area it covers). It stops after a handful of images, so the
    ///     cost does not grow with the size of the job.
    /// </remarks>
    internal static class OcrResolutionDetector
    {
        /// <summary>Resolution used when nothing can be measured (for example a job without raster images).</summary>
        public const int FallbackResolution = 300;

        /// <summary>Lower limit: below this the recognition quality drops sharply.</summary>
        public const int MinResolution = 200;

        /// <summary>Upper limit: above this the cost is not worth the gain for text documents.</summary>
        public const int MaxResolution = 400;

        private const int RoundingStep = 25;

        // Images smaller than about 2.8 inches in both directions (logos, stamps) are ignored, and the pass stops after
        // 8 page-sized images. Written to the Ghostscript standard output, one "dpi width_in_points" line per image.
        private const string HookProgram =
            "userdict begin /__cnt 0 def /__out (%stdout) (w) file def " +
            "/__orig_image systemdict /image get def " +
            "/__orig_colorimage systemdict /colorimage get def " +
            "/__orig_imagemask systemdict /imagemask get def " +
            "/__log { matrix currentmatrix matrix defaultmatrix matrix invertmatrix matrix concatmatrix /__m exch def " +
            "/__wp __m 0 get dup mul __m 1 get dup mul add sqrt def " +
            "/__hp __m 2 get dup mul __m 3 get dup mul add sqrt def " +
            "__wp 200 gt __hp 200 gt and { dup 72 mul __wp div cvi 20 string cvs __out exch writestring " +
            "__out ( ) writestring __wp cvi 20 string cvs __out exch writestring __out (\\n) writestring __out flushfile " +
            "/__cnt __cnt 1 add def __cnt 8 ge { quit } if } if pop } bind def " +
            "/__wd { dup type /dicttype eq { dup dup /ImageType get 1 eq { /Width get } { pop 0 } ifelse __log } " +
            "{ 4 index __log } ifelse } bind def " +
            "/__wc { 1 index { dup 5 add index } { 6 index } ifelse } bind def " +
            "/__fix { count __c sub dup 0 gt { { pop } repeat } { pop } ifelse } bind def " +
            "/image { count /__c exch def { __wd } stopped { __fix } if __orig_image } bind def " +
            "/imagemask { count /__c exch def { __wd } stopped { __fix } if __orig_imagemask } bind def " +
            "/colorimage { count /__c exch def { __wc __log } stopped { __fix } if __orig_colorimage } bind def end";

        private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

        /// <summary>
        ///     Measures the job's scan resolution.
        /// </summary>
        /// <param name="sourceFiles">The PostScript (or other) files of the print job</param>
        /// <param name="tempFolder">A writable folder for the short-lived measurement file</param>
        /// <returns>The resolution in dpi, between <see cref="MinResolution" /> and <see cref="MaxResolution" /></returns>
        public static int Detect(IEnumerable<string> sourceFiles, string tempFolder)
        {
            var files = sourceFiles?.Where(f => !string.IsNullOrEmpty(f)).ToList();
            if (files == null || files.Count == 0)
                return FallbackResolution;

            var outputFile = Path.Combine(tempFolder, "ocr-resolution-" + Guid.NewGuid().ToString("N") + ".txt");
            try
            {
                Directory.CreateDirectory(tempFolder);

                var args = new List<string>
                {
                    "gs", "-dNODISPLAY", "-dBATCH", "-dNOPAUSE", "-dSAFER", "-dQUIET",
                    "-sstdout=" + outputFile, "-c", HookProgram, "-f"
                };
                args.AddRange(files);

                try
                {
                    GhostscriptCall.CallAPI(args.ToArray());
                }
                catch (ExternalException ex)
                {
                    // the pass ends with a "quit" once enough images were measured, which is reported as an error code
                    Logger.Debug("OCR resolution measurement ended with code {0}", ex.ErrorCode);
                }

                var dpi = ParseMeasurements(outputFile);
                Logger.Info("OCR resolution measured from the job: {0} dpi", dpi);
                return dpi;
            }
            catch (Exception ex)
            {
                Logger.Warn(ex, "The OCR resolution could not be measured; using {0} dpi", FallbackResolution);
                return FallbackResolution;
            }
            finally
            {
                try
                {
                    if (File.Exists(outputFile))
                        File.Delete(outputFile);
                }
                catch (Exception ex)
                {
                    Logger.Debug(ex, "Could not delete the measurement file");
                }
            }
        }

        private static int ParseMeasurements(string outputFile)
        {
            if (!File.Exists(outputFile))
                return FallbackResolution;

            var measured = new List<int>();
            foreach (var line in File.ReadAllLines(outputFile))
            {
                var parts = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length >= 1
                    && int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var dpi)
                    && dpi >= 50)
                    measured.Add(dpi);
            }

            return Choose(measured);
        }

        /// <summary>
        ///     Chooses the resolution from the measured values: the median, rounded and kept within the limits.
        /// </summary>
        internal static int Choose(IList<int> measured)
        {
            if (measured == null || measured.Count == 0)
                return FallbackResolution;

            var sorted = measured.OrderBy(v => v).ToList();
            var median = sorted[sorted.Count / 2];
            var rounded = (int)Math.Round(median / (double)RoundingStep) * RoundingStep;
            return Math.Max(MinResolution, Math.Min(MaxResolution, rounded));
        }
    }
}
