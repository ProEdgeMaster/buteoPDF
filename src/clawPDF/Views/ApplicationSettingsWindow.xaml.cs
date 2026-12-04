using System;
using System.Collections.Generic;
using System.Windows;
using clawSoft.clawPDF.Core.Policies;
using clawSoft.clawPDF.Core.Settings;
using clawSoft.clawPDF.Helper;
using clawSoft.clawPDF.Shared.Helper;
using clawSoft.clawPDF.ViewModels;
using Wpf.Ui.Appearance;

namespace clawSoft.clawPDF.Views
{
    internal partial class ApplicationSettingsWindow
    {
        private readonly ApplicationTheme _fluentTheme;

        public ApplicationSettingsWindow()
        {
            InitializeComponent();
            _fluentTheme = FluentWindowHelper.ApplyTheme(this);
        }

        public ApplicationSettingsWindow(ApplicationSettings applicationSettings,
            ApplicationProperties applicationProperties, IEnumerable<ConversionProfile> conversionProfiles)
            : this()
        {
            GeneralTabUserControl.ViewModel.ApplicationSettings = applicationSettings;
            GeneralTabUserControl.ViewModel.ApplicationProperties = applicationProperties;
            GeneralTabUserControl.PreviewLanguageAction = PreviewLanguageAction;
            TitleTabUserControl.ViewModel.ApplyTitleReplacements(applicationSettings.TitleReplacement);
            DebugTabUserControl.ViewModel.ApplicationSettings = applicationSettings;
            DebugTabUserControl.UpdateSettings = UpdateSettingsAction;
            PrinterTabUserControl.ViewModel.ConversionProfiles = conversionProfiles;
            PrinterTabUserControl.ViewModel.ApplicationSettings = applicationSettings;
        }

        private ApplicationSettingsViewModel ViewModel => (ApplicationSettingsViewModel)DataContext;

        private void UpdateSettingsAction(clawPDFSettings settings)
        {
            GeneralTabUserControl.ViewModel.ApplicationSettings = settings.ApplicationSettings;
            GeneralTabUserControl.ViewModel.ApplicationProperties = settings.ApplicationProperties;
            TitleTabUserControl.ViewModel.ApplyTitleReplacements(settings.ApplicationSettings.TitleReplacement);
            PrinterTabUserControl.ViewModel.ConversionProfiles = settings.ConversionProfiles;
            PrinterTabUserControl.ViewModel.ApplicationSettings = settings.ApplicationSettings;
        }

        private void PreviewLanguageAction()
        {
            TranslationHelper.Instance.TranslatorInstance.Translate(this);
            TranslationHelper.Instance.TranslatorInstance.Translate(PrinterTabUserControl);
            PrinterTabUserControl.UpdateProfilesList();
            TranslationHelper.Instance.TranslatorInstance.Translate(TitleTabUserControl);
            TranslationHelper.Instance.TranslatorInstance.Translate(DebugTabUserControl);
        }

        private void SaveButton_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = true;
        }

        private void ApplicationSettingsWindow_OnLoaded(object sender, RoutedEventArgs e)
        {
            FluentWindowHelper.ApplyBackdrop(this, _fluentTheme);

            TranslationHelper.Instance.TranslatorInstance.Translate(this);

            // settings set by Group Policy cannot be changed here
            PolicyUiHelper.LockIfManaged(GeneralTabUserControl.LanguageBox, PolicyNames.Language);
            PolicyUiHelper.LockIfManaged(GeneralTabUserControl.ChangeThemeComboBox, PolicyNames.Theme);
            PolicyUiHelper.LockIfManaged(GeneralTabUserControl.ChangeDefaultPrinterComboBox, PolicyNames.AskSwitchDefaultPrinter);
            PolicyUiHelper.LockIfManaged(GeneralTabUserControl.ChangePrinterDialogTopMostComboBox, PolicyNames.PrinterDialogTopMost);
            PolicyUiHelper.LockIfManaged(DebugTabUserControl.LoggingLevelComboBox, PolicyNames.LoggingLevel);
        }

        private void ApplicationSettingsWindow_OnClosed(object sender, EventArgs e)
        {
            TranslationHelper.Instance.RevertTemporaryTranslation();
        }
    }
}