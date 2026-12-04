using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows;
using System.Linq;
using clawSoft.clawPDF.Core.Helper;
using clawSoft.clawPDF.Core.Settings;
using clawSoft.clawPDF.Helper;
using clawSoft.clawPDF.Shared.Helper;
using clawSoft.clawPDF.Shared.Helper.Logging;
using clawSoft.clawPDF.Shared.ViewModels;
using clawSoft.clawPDF.Shared.Views;
using clawSoft.clawPDF.ViewModels.UserControls;
using Microsoft.Win32;
using pdfforge.DataStorage.Storage;

namespace clawSoft.clawPDF.Views.UserControls
{
    internal partial class DebugTab
    {
        private static readonly TranslationHelper TranslationHelper = TranslationHelper.Instance;

        public DebugTab()
        {
            InitializeComponent();
            InitializeComponent();
            if (TranslationHelper.IsInitialized) TranslationHelper.TranslatorInstance.Translate(this);
        }

        public Action<clawPDFSettings> UpdateSettings { get; set; }

        public DebugTabViewModel ViewModel => (DebugTabViewModel)DataContext;

        private void ShowLogButton_OnClick(object sender, RoutedEventArgs e)
        {
            if (File.Exists(LoggingHelper.LogFile))
            {
                Process.Start(LoggingHelper.LogFile);
            }
            else
            {
                var caption = TranslationHelper.Instance.TranslatorInstance.GetTranslation("ApplicationSettingsWindow",
                    "NoLogFile",
                    "No log file");
                var message = TranslationHelper.Instance.TranslatorInstance.GetTranslation("ApplicationSettingsWindow",
                    "NoLogFileAvailable", "There is currently no log file available.");
                MessageWindow.ShowTopMost(message, caption, MessageWindowButtons.OK, MessageWindowIcon.Warning);
            }
        }

        private void ClearLogButton_OnClick(object sender, RoutedEventArgs e)
        {
            if (File.Exists(LoggingHelper.LogFile)) File.WriteAllText(LoggingHelper.LogFile, "");
        }

        private void clawPDFTestPageButton_OnClick(object sender, RoutedEventArgs e)
        {
            if (!QuerySaveModifiedSettings())
                return;

            JobInfoQueue.Instance.AddTestPage();
        }

        private void WindowsTestPageButton_OnClick(object sender, RoutedEventArgs e)
        {
            if (!QuerySaveModifiedSettings())
                return;
            var printerHelper = new PrinterHelper();
            printerHelper.PrintWindowsTestPage(ViewModel.ApplicationSettings.PrimaryPrinter);
        }

        private bool QuerySaveModifiedSettings()
        {
            if (!AppSettingsAreModified())
                return true; //No changes -> proceed

            var message = TranslationHelper.Instance.TranslatorInstance.GetTranslation("ApplicationSettingsWindow",
                "AskSaveModifiedSettings",
                "You have modified the application settings. In order to print a test page with the new settings, you have to save them first.\r\nDo you want to save the application settings now?");
            var caption = TranslationHelper.Instance.TranslatorInstance.GetTranslation("ApplicationSettingsWindow",
                "AppSettings",
                "Application Settings");

            var response = MessageWindow.ShowTopMost(message, caption, MessageWindowButtons.YesNo,
                MessageWindowIcon.Question);
            if (response == MessageWindowResponse.Yes) //Proceed with saved settings
            {
                SaveAppSettings();
                return true;
            }

            if (response == MessageWindowResponse.No) //Proceed with old settings
                return true;
            return false; //Cancel Testprinting
        }

        private bool AppSettingsAreModified()
        {
            return !ViewModel.ApplicationSettings.Equals(SettingsHelper.Settings.ApplicationSettings);
        }

        private void SaveAppSettings()
        {
            SettingsHelper.Settings.ApplicationSettings = ViewModel.ApplicationSettings.Copy();
            SettingsHelper.ApplySettings(SettingsHelper.Settings);
        }

        private void SaveIniButton_OnClick(object sender, RoutedEventArgs e)
        {
            var saveFileDialog = new SaveFileDialog();

            saveFileDialog.Filter = TranslationHelper.Instance.TranslatorInstance.GetTranslation(
                "ApplicationSettingsWindow",
                "IniFileFilter", "INI files (*.ini)|*.ini");
            saveFileDialog.FileName = "ButeoPDF.ini";

            if (saveFileDialog.ShowDialog() != true)
                return;

            // The file is meant to be copied to other computers: it never carries passwords, not even protected ones.
            var export = SettingsHelper.Settings.Copy();
            SecretsRemover.RemoveSecrets(export);

            var ini = new IniStorage(Encoding.UTF8);
            export.SaveData(ini, saveFileDialog.FileName);

            MessageWindow.ShowTopMost(
                TranslationHelper.Instance.TranslatorInstance.GetTranslation("ApplicationSettingsWindow",
                    "ExportWithoutPasswords",
                    "The settings were exported without any passwords. Where a password is needed, ButeoPDF asks for it when the document is converted."),
                TranslationHelper.Instance.TranslatorInstance.GetTranslation("ApplicationSettingsWindow",
                    "ExportDone", "Settings exported"),
                MessageWindowButtons.OK, MessageWindowIcon.Info);
        }

        private void LoadIniButton_OnClick(object sender, RoutedEventArgs e)
        {
            var openFileDialog = new OpenFileDialog();

            openFileDialog.Filter = TranslationHelper.Instance.TranslatorInstance.GetTranslation(
                "ApplicationSettingsWindow",
                "IniFileFilter", "INI files (*.ini)|*.ini");
            openFileDialog.FileName = "ButeoPDF.ini";

            if (openFileDialog.ShowDialog() != true)
                return;

            var message = TranslationHelper.Instance.TranslatorInstance.GetTranslation("ApplicationSettingsWindow",
                "LoadSettingsFromFileWarning",
                "By loading the file all settings and profiles will be overwritten. Do you want to continue?");
            var caption = TranslationHelper.Instance.TranslatorInstance.GetTranslation("ApplicationSettingsWindow",
                "OverwriteAllSettings",
                "Overwrite all settings");
            if (MessageWindow.ShowTopMost(message, caption, MessageWindowButtons.YesNo, MessageWindowIcon.Warning) !=
                MessageWindowResponse.Yes)
                return;

            var ini = new IniStorage(Encoding.UTF8);

            var settings = SettingsHelper.CreateEmptySettings();
            settings.LoadData(ini, openFileDialog.FileName, SettingsHelper.UpgradeSettings);

            if (!SettingsHelper.CheckValidSettings(settings))
            {
                message = TranslationHelper.Instance.TranslatorInstance.GetTranslation("ApplicationSettingsWindow",
                    "InvalidSettingsWarning",
                    "The file does not appear to contain valid ButeoPDF settings.");
                caption = TranslationHelper.Instance.TranslatorInstance.GetTranslation("ApplicationSettingsWindow",
                    "InvalidSettings",
                    "Invalid settings");

                MessageWindow.ShowTopMost(message, caption, MessageWindowButtons.OK, MessageWindowIcon.Error);
                return;
            }

            SettingsHelper.ApplySettings(settings);

            if (UpdateSettings != null) UpdateSettings(settings);

            var viewModel = ViewModel;
            DataContext = null;
            viewModel.ApplicationSettings = settings.ApplicationSettings;
            DataContext = viewModel;

            ShowImportReview(settings);
        }

        /// <summary>
        ///     The imported file has no passwords. Tells the user which profiles can not work until a password is entered
        ///     (profiles with automatic saving can not ask) and which certificate files are missing on this computer.
        /// </summary>
        private void ShowImportReview(clawPDFSettings settings)
        {
            var issues = ImportReviewer.Review(settings);
            if (issues.Count == 0) return;

            var translator = TranslationHelper.Instance.TranslatorInstance;
            var sb = new StringBuilder();
            sb.AppendLine(translator.GetTranslation("ApplicationSettingsWindow", "ImportReviewIntro",
                "The settings were imported. Passwords are not stored in the file: ButeoPDF asks for them when a document is converted, but profiles with automatic saving cannot ask. These profiles need attention:"));
            sb.AppendLine();

            foreach (var group in issues.GroupBy(i => i.ProfileName))
            {
                sb.AppendLine("• " + group.Key);
                foreach (var issue in group)
                    if (issue.Kind == ImportIssueKind.AutoSavePasswordMissing)
                        sb.AppendLine("    - " + translator.GetFormattedTranslation("ApplicationSettingsWindow",
                                          "ImportReviewPassword",
                                          "enter the {0} password in the profile settings (or turn off automatic saving)",
                                          issue.Detail));
                    else
                        sb.AppendLine("    - " + translator.GetFormattedTranslation("ApplicationSettingsWindow",
                                          "ImportReviewCertificate",
                                          "the certificate file does not exist on this computer: {0}", issue.Detail));
            }

            MessageWindow.ShowTopMost(sb.ToString().TrimEnd(),
                translator.GetTranslation("ApplicationSettingsWindow", "ImportReviewTitle", "Settings imported"),
                MessageWindowButtons.OK, MessageWindowIcon.Info);
        }
    }
}
