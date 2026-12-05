using System;
using System.Collections.Generic;
using System.Linq;
using ButeoPDF.Core.Jobs;
using ButeoPDF.Core.Settings;
using ButeoPDF.Core.Settings.Enums;
using ButeoPDF.Utilities;
using SystemInterface.IO;

namespace ButeoPDF.Core.Ghostscript.OutputDevices
{
    public class OCRDevice : OutputDevice
    {
        private readonly bool _useOCRDevice = true;

        public OCRDevice(IJob job) : base(job)
        {
        }

        public OCRDevice(IJob job, IFile file, IOsHelper osHelper) : base(job, file, osHelper)
        {
        }

        protected override void AddDeviceSpecificParameters(IList<string> parameters)
        {
            parameters.Add("-sDEVICE=ocr");
            parameters.Add("-dCompatibilityLevel=1.4");
            parameters.Add("-dPDFSETTINGS=/default");
            parameters.Add("-dEmbedAllFonts=true");

            SetPageOrientation(parameters, DistillerDictonaries);

            if (_useOCRDevice)
                AddOCRDeviceParameters(parameters);
        }

        private void AddOCRDeviceParameters(IList<string> parameters)
        {
            AddOcrParameters(parameters, Job);
        }

        /// <summary>
        ///     Adds the resolution and language parameters shared by all Ghostscript OCR devices. In automatic mode the
        ///     resolution is measured from the scanned pages of the job.
        /// </summary>
        public static void AddOcrParameters(IList<string> parameters, IJob job)
        {
            var ocrSettings = job.Profile.OCRSettings;
            var resolution = OCRSettings.NormalizeResolution(ocrSettings.OCRResolution);
            if (resolution == OCRSettings.AutomaticResolution)
                resolution = OcrResolutionDetector.Detect(
                    job.JobInfo.SourceFiles.Select(f => f.Filename), job.JobTempFolder);

            // kept for the metadata of the document (XMP, metadata file): the value that was really used
            job.JobInfo.Metadata.OcrResolution = resolution;
            job.JobInfo.Metadata.OcrLanguage = ocrSettings.OCRLanguage ?? "";

            parameters.Add("-r" + resolution);
            parameters.Add("-sOCRLanguage=" + ocrSettings.OCRLanguage);
        }

        private void SetPageOrientation(IList<string> parameters, IList<string> distillerDictonaries)
        {
            switch (Job.Profile.PdfSettings.PageOrientation)
            {
                case PageOrientation.Landscape:
                    parameters.Add("-dAutoRotatePages=/None");
                    distillerDictonaries.Add("<</Orientation 3>> setpagedevice");
                    break;

                case PageOrientation.Automatic:
                    parameters.Add("-dAutoRotatePages=/PageByPage");
                    parameters.Add("-dParseDSCComments=false"); //necessary for automatic rotation
                    break;
                //case  PageOrientation.Portrait:
                default:
                    parameters.Add("-dAutoRotatePages=/None");
                    distillerDictonaries.Add("<</Orientation 0>> setpagedevice");
                    break;
            }
        }

        protected override string ComposeOutputFilename()
        {
            return Job.JobTempFileName + ".txt";
        }
    }
}