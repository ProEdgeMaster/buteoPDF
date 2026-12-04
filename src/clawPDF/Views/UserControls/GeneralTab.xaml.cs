using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Navigation;
using ButeoPDF.Helper;
using ButeoPDF.Shared.Helper;
using ButeoPDF.Utilities;
using ButeoPDF.ViewModels.UserControls;
using ButeoPDF.Shared.DynamicTranslator;

namespace ButeoPDF.Views.UserControls
{
    internal partial class GeneralTab
    {
        private static readonly TranslationHelper TranslationHelper = TranslationHelper.Instance;

        public GeneralTab()
        {
            InitializeComponent();
            if (TranslationHelper.IsInitialized) TranslationHelper.TranslatorInstance.Translate(this);
        }

        public Action PreviewLanguageAction { private get; set; }

        public GeneralTabViewModel ViewModel => (GeneralTabViewModel)DataContext;

        public Visibility RequiresUacVisibility =>
            new OsHelper().UserIsAdministrator() ? Visibility.Collapsed : Visibility.Visible;

        private void LanguagePreviewButton_Click(object sender, RoutedEventArgs e)
        {
            TranslationHelper.Instance.SetTemporaryTranslation((Language)LanguageBox.SelectionBoxItem);
            TranslationHelper.Instance.TranslatorInstance.Translate(this);
            TranslationHelper.Instance.TranslateProfileList(SettingsHelper.Settings.ConversionProfiles);
            //overwrite items of comboboxes with translated items
            ChangeDefaultPrinterComboBox.ItemsSource = ViewModel.AskSwitchPrinterValues;
            ChangeDefaultPrinterComboBox.SelectedValue = ViewModel.ApplicationSettings.AskSwitchDefaultPrinter;
            ChangePrinterDialogTopMostComboBox.ItemsSource = ViewModel.AskPrinterDialogTopMostValues;
            ChangePrinterDialogTopMostComboBox.SelectedValue = ViewModel.ApplicationSettings.PrinterDialogTopMost;
            PreviewLanguageAction();
        }

        private void DownloadHyperlink_OnRequestNavigate(object sender, RequestNavigateEventArgs e)
        {
            Process.Start(Urls.clawPDFWebsiteURL);
            e.Handled = true;
        }
    }
}