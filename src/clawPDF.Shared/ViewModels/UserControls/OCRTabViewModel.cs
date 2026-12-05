using System;
using System.Collections.Generic;
using ButeoPDF.Core.Settings;
using ButeoPDF.Core.Settings.Enums;
using ButeoPDF.Shared.Helper;
using ButeoPDF.Shared.DynamicTranslator;

namespace ButeoPDF.Shared.ViewModels.UserControls
{
    public class OCRTabViewModel : CurrentProfileViewModel
    {
        private static readonly TranslationHelper TranslationHelper = TranslationHelper.Instance;

        public OCRTabViewModel()
        {
            ProfileChanged += OnProfileChanged;
        }

        public string OCRLanguage
        {
            get
            {
                if (CurrentProfile == null)
                    return "por";
                return CurrentProfile.OCRSettings.OCRLanguage;
            }
            set
            {
                if (CurrentProfile == null) return;
                CurrentProfile.OCRSettings.OCRLanguage = value;
            }
        }

        /// <summary>
        ///     The OCR resolution as shown to the user: "Auto" or a number of dpi.
        /// </summary>
        public string OCRResolutionText
        {
            get
            {
                if (CurrentProfile == null)
                    return OCRSettings.ResolutionToText(OCRSettings.AutomaticResolution);
                return OCRSettings.ResolutionToText(CurrentProfile.OCRSettings.OCRResolution);
            }
            set
            {
                if (CurrentProfile == null) return;
                CurrentProfile.OCRSettings.OCRResolution = OCRSettings.ResolutionFromText(value);
                RaisePropertyChanged("OCRResolutionText");
            }
        }

        private void OnProfileChanged(object sender, EventArgs eventArgs)
        {
            RaisePropertyChangedForEncryptionProperties();
        }

        private void RaisePropertyChangedForEncryptionProperties()
        {
            RaisePropertyChanged("OCRLanguage");
            RaisePropertyChanged("OCRResolutionText");
        }
    }
}