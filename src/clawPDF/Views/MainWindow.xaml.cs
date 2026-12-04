using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using clawSoft.clawPDF.Helper;
using clawSoft.clawPDF.Shared.Helper;
using clawSoft.clawPDF.Shared.Helper.Logging;
using clawSoft.clawPDF.Threading;
using Wpf.Ui.Appearance;

namespace clawSoft.clawPDF.Views
{
    internal partial class MainWindow
    {
        private readonly ApplicationTheme _fluentTheme;

        public MainWindow()
        {
            // WPF UI (Fluent) resources are scoped to this window only; they must be merged before the XAML is loaded.
            _fluentTheme = FluentWindowHelper.AddResources(this);

            InitializeComponent();
        }

        private void AppSettingsButton_OnClick(object sender, RoutedEventArgs e)
        {
            var settings = SettingsHelper.Settings;
            var currentLanguage = settings.ApplicationSettings.Language;

            var tmpSettings = settings.ApplicationSettings.Copy();
            var tmpProperties = settings.ApplicationProperties.Copy();
            var window = new ApplicationSettingsWindow(tmpSettings, tmpProperties,
                settings.ConversionProfiles);

            if (window.ShowDialog() == true)
            {
                settings.ApplicationSettings = tmpSettings;
                settings.ApplicationProperties = tmpProperties;
                if (!string.Equals(currentLanguage, settings.ApplicationSettings.Language,
                    StringComparison.OrdinalIgnoreCase))
                {
                    TranslationHelper.Instance.InitTranslator(settings.ApplicationSettings.Language);
                    TranslationHelper.Instance.TranslatorInstance.Translate(this);
                }

                SettingsHelper.SaveSettings();
            }

            //Translation of profiles are stored in their name property and could have been changed in the AppSettingsWindow
            //To include the current language it must be translated here
            TranslationHelper.Instance.TranslateProfileList(SettingsHelper.Settings.ConversionProfiles);

            LoggingHelper.ChangeLogLevel(settings.ApplicationSettings.LoggingLevel);
        }

        private void ProfileSettingsButton_OnClick(object sender, RoutedEventArgs e)
        {
            var window = new ProfileSettingsWindow(SettingsHelper.Settings);
            window.ShowDialog();
        }

        private void MainWindow_OnLoaded(object sender, RoutedEventArgs e)
        {
            // Mica backdrop and the matching light/dark title bar
            FluentWindowHelper.ApplyBackdrop(this, _fluentTheme);

            TranslationHelper.Instance.TranslatorInstance.Translate(this);
            SetIconButtonNames();

            ApplicationNameText.Text = "ButeoPDF " + VersionHelper.Instance.FormatWithThreeDigits();

            var welcomeSettingsHelper = new WelcomeSettingsHelper();
            if (welcomeSettingsHelper.IsFirstRun())
                welcomeSettingsHelper.SetCurrentApplicationVersionAsWelcomeVersionInRegistry();
        }

        /// <summary>
        ///     The three icon-only buttons need a text for screen readers and tooltips (WCAG 4.1.2, 2.5.8).
        /// </summary>
        private void SetIconButtonNames()
        {
            var translator = TranslationHelper.Instance.TranslatorInstance;
            SetButtonName(InfoButton, translator.GetTranslation("MainWindow", "InfoButtonName", "About ButeoPDF"));
            SetButtonName(HelpButton, translator.GetTranslation("MainWindow", "HelpButtonName", "Help"));
            SetButtonName(HeartButton, translator.GetTranslation("MainWindow", "HeartButtonName", "Support ButeoPDF"));
        }

        private static void SetButtonName(System.Windows.Controls.Button button, string name)
        {
            AutomationProperties.SetName(button, name);
            button.ToolTip = name;
        }

        private void InfoButton_Click(object sender, RoutedEventArgs e)
        {
            var w = new AboutWindow();
            w.ShowDialog();
        }

        private void HelpButton_Click(object sender, RoutedEventArgs e)
        {
            ShowUrlInBrowser(Urls.clawPDFWikiURL);
        }

        private void HeartButton_Click(object sender, RoutedEventArgs e)
        {
            ShowUrlInBrowser(Urls.clawSoftSponsorUrl);
        }

        private void ShowUrlInBrowser(string url)
        {
            if (string.IsNullOrWhiteSpace(url))
                return;

            try
            {
                Process.Start(url);
            }
            catch (Win32Exception)
            {
            }
            catch (FileNotFoundException)
            {
            }
        }

        private void MainWindow_OnDragEnter(object sender, DragEventArgs e)
        {
            DragAndDropHelper.DragEnter(e);
        }

        private void MainWindow_OnDrop(object sender, DragEventArgs e)
        {
            DragAndDropHelper.Drop(e);
        }

        public static bool? ShowDialogTopMost()
        {
            var w = new MainWindow();
            return TopMostHelper.ShowDialogTopMost(w, true);
        }

        private void MainWindow_OnClose(object sender, EventArgs e)
        {
            if (!ThreadManager.Instance.IsBackgroundMode)
                Environment.Exit(0);
        }
    }
}
