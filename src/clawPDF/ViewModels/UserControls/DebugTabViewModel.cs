using System;
using System.Collections.Generic;
using ButeoPDF.Core.Settings.Enums;
using ButeoPDF.Shared.Helper;
using ButeoPDF.Shared.DynamicTranslator;

namespace ButeoPDF.ViewModels.UserControls
{
    internal class DebugTabViewModel : ApplicationSettingsViewModel
    {
        public IEnumerable<EnumValue<LoggingLevel>> LoggingValues =>
            TranslationHelper.Instance.TranslatorInstance.GetEnumTranslation<LoggingLevel>();

        public bool ProfileManagementIsEnabled => true;

        protected override void OnSettingsChanged(EventArgs e)
        {
            base.OnSettingsChanged(e);

            RaisePropertyChanged("ProfileManagementIsEnabled");
        }
    }
}