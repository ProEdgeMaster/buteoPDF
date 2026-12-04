using System;
using System.Collections.Generic;
using ButeoPDF.Core.Settings.Enums;
using ButeoPDF.PDFProcessing;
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
                    return "por+eng";
                return PDFProcessor.DeterminePdfVersion(CurrentProfile);
            }
            set => CurrentProfile.OCRSettings.OCRLanguage = value;
        }

        private void OnProfileChanged(object sender, EventArgs eventArgs)
        {
            RaisePropertyChangedForEncryptionProperties();
        }

        private void RaisePropertyChangedForEncryptionProperties()
        {
            RaisePropertyChanged("OCRLanguage");
        }
    }
}