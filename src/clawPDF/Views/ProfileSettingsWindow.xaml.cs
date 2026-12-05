using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using ButeoPDF.Core.Actions;
using ButeoPDF.Core.Policies;
using ButeoPDF.Core.Settings;
using ButeoPDF.Helper;
using ButeoPDF.Shared.Helper;
using ButeoPDF.Shared.ViewModels;
using ButeoPDF.Shared.Views;
using ButeoPDF.Shared.Views.ActionControls;
using ButeoPDF.Utilities.Tokens;
using ButeoPDF.ViewModels;
using ButeoPDF.Views.ActionControls;
using Wpf.Ui.Appearance;

namespace ButeoPDF.Views
{
    internal partial class ProfileSettingsWindow
    {
        private static readonly TranslationHelper TranslationHelper = TranslationHelper.Instance;
        private readonly TokenReplacer _tokenReplacer = TokenHelper.TokenReplacerWithPlaceHolders;

        private readonly ApplicationTheme _fluentTheme;

        public ProfileSettingsWindow(clawPDFSettings settings)
        {
            InitializeComponent();
            _fluentTheme = FluentWindowHelper.ApplyTheme(this);
            ViewModel = CreateViewModel(settings);

            ViewModel.ConversionProfilesView.CurrentChanged += OnConversionProfilesViewOnCurrentChanged;
            ViewModel.CurrentProfilePropertyChanged();

            AddActions();

            UpdateTabControls(ViewModel.CurrentProfile);

            if (ViewModel.CurrentProfile != null)
                DocumentTabUserControl.UpdateFontLabel(ViewModel.CurrentProfile.Stamping);
        }

        private ProfileSettingsViewModel ViewModel
        {
            get => (ProfileSettingsViewModel)DataContext;
            set => DataContext = value;
        }

        public clawPDFSettings Settings => ViewModel.Settings;

        private ProfileSettingsViewModel CreateViewModel(clawPDFSettings settings)
        {
            var viewModel = new ProfileSettingsViewModel(settings);

            viewModel.QueryProfileName = QueryProfileName;
            viewModel.QueryDeleteProfile = QueryDeleteProfile;
            viewModel.QueryDeleteProfileWithPrinterMapping = QueryDeleteProfileWithPrinterMapping;
            viewModel.QueryDiscardChanges = QueryDiscardUnsavedChanges;
            viewModel.QueryIgnoreDefectiveProfiles = QueryIgnoreDefectiveProfiles;
            viewModel.UpdateLayoutProfilesBoxAction = ProfilesBoxUpdateLayout;

            viewModel.CloseViewAction = delegate (bool? result) { DialogResult = result; };

            viewModel.InvalidProfileMessage = TranslationHelper.TranslatorInstance.GetTranslation(
                "ProfileSettingsWindow",
                "InvalidProfileName", "The entered profile name is invalid or does already exist.");

            return viewModel;
        }

        private void AddActions()
        {
            AddAction(new BackgroundActionControl());
            AddAction(new CoverActionControl());
            AddAction(new AttachmentActionControl());
            AddAction(new PrintActionControl());
            var policies = PolicyManager.Current;

            // features switched off by Group Policy are not offered at all
            if (!policies.IsFeatureDisabled(PolicyNames.DisableEmailClient))
            {
                AddAction(new OutlookActionControl());
                AddAction(new EmailClientActionControl());
            }
            if (!policies.IsFeatureDisabled(PolicyNames.DisableSmtp))
                AddAction(new EmailSmtpActionControl());
            if (!policies.IsFeatureDisabled(PolicyNames.DisableScripting))
                AddAction(new ScriptActionControl());
            if (!policies.IsFeatureDisabled(PolicyNames.DisableFtp))
                AddAction(new FtpActionControl(_tokenReplacer));
        }

        private void AddAction(ActionControl action)
        {
            ActionsTabUserControl.ViewModel.AddAction(action);
        }

        private void OnConversionProfilesViewOnCurrentChanged(object sender, EventArgs e)
        {
            UpdateTabControls(ViewModel.CurrentProfile);

            if (ViewModel.CurrentProfile != null)
                DocumentTabUserControl.UpdateFontLabel(ViewModel.CurrentProfile.Stamping);
        }

        private void UpdateTabControls(ConversionProfile currentProfile)
        {
            DocumentTabUserControl.ViewModel.CurrentProfile = currentProfile;
            SaveTabUserControl.ViewModel.CurrentProfile = currentProfile;
            AutosaveTabUserControl.ViewModel.CurrentProfile = currentProfile;
            ActionsTabUserControl.ViewModel.CurrentProfile = currentProfile;
            ImageFormatsTabUserControl.ViewModel.CurrentProfile = currentProfile;
            PdfTabUserControl.ViewModel.CurrentProfile = currentProfile;
            OCRTabUserControl.ViewModel.CurrentProfile = currentProfile;
        }

        private string QueryProfileName(string profileName)
        {
            var f = new InputBoxWindow();
            f.IsValidInput = ViewModel.ProfilenameIsValid;
            f.QuestionText = TranslationHelper.TranslatorInstance.GetTranslation("ProfileSettingsWindow",
                "EnterProfileName",
                "Please enter profile name:");

            if (profileName != null)
                f.InputText = profileName;
            else
                f.InputText =
                    TranslationHelper.TranslatorInstance.GetTranslation("ProfileSettingsWindow", "NewProfile",
                        "New Profile");

            f.Title = TranslationHelper.TranslatorInstance.GetTranslation("ProfileSettingsWindow", "ProfileName",
                "Profile name");

            if (f.ShowDialog() != true)
                return null;

            return f.InputText;
        }

        private bool QueryDeleteProfile()
        {
            var message = TranslationHelper.TranslatorInstance.GetFormattedTranslation("ProfileSettingsWindow",
                "ReallyDeleteProfile",
                "Do you really want to the delete '{0}'?", ViewModel.CurrentProfile.Name);
            var caption = TranslationHelper.TranslatorInstance.GetTranslation("ProfileSettingsWindow", "DeleteProfile",
                "Delete profile");
            if (MessageWindow.ShowTopMost(message, caption, MessageWindowButtons.YesNo, MessageWindowIcon.Question) !=
                MessageWindowResponse.Yes)
                return false;
            return true;
        }

        private bool QueryDeleteProfileWithPrinterMapping(string profileName, string printerName)
        {
            var message = TranslationHelper.TranslatorInstance.GetFormattedTranslation("ProfileSettingsWindow",
                "DeleteProfileWithMappedPrinter",
                "The profile '{0}' is assigned to the printer '{1}'. If you delete this profile, the printer will use the default profile instead. Do you want to proceed?",
                profileName, printerName);
            var caption = TranslationHelper.TranslatorInstance.GetTranslation("ProfileSettingsWindow",
                "ProfileHasPrinterTitle",
                "Printer assignment");
            if (MessageWindow.ShowTopMost(message, caption, MessageWindowButtons.YesNo, MessageWindowIcon.Question) !=
                MessageWindowResponse.Yes)
                return false;
            return true;
        }

        private void ProfileSettingsWindow_OnLoaded(object sender, RoutedEventArgs e)
        {
            FluentWindowHelper.ApplyBackdrop(this, _fluentTheme);

            TranslationHelper.TranslatorInstance.Translate(this);
            SetProfileButtonNames();

            PolicyUiHelper.LockIfManaged(ProfileManagement, PolicyNames.LockProfileManagement);
            PolicyUiHelper.LockIfManaged(AutosaveTabUserControl, PolicyNames.OutputFolder);
            PolicyUiHelper.LockIfManaged(OCRTabUserControl, PolicyNames.OcrLanguage);
            LockPolicyControls();

            ViewModel.CurrentProfilePropertyChanged();

            ActionsTabUserControl.ViewModel.SelectFirstEnabledOrFirstAction();
        }

        /// <summary>Locks the controls of the audit, syslog, OCR resolution and accessibility policies.</summary>
        private void LockPolicyControls()
        {
            void Lock(FrameworkElement owner, string policy, params string[] controls)
            {
                foreach (var name in controls)
                    PolicyUiHelper.LockIfManaged(owner.FindName(name) as FrameworkElement, policy);
            }

            Lock(DocumentTabUserControl, PolicyNames.RequireAuditTrail, "RecordMetadataCheckBox",
                "WriteEventLogCheckBox");
            Lock(DocumentTabUserControl, PolicyNames.AuditFolder, "AuditFolderTextBox");
            Lock(DocumentTabUserControl, PolicyNames.SyslogHost, "SyslogEnabledCheckBox", "SyslogHostTextBox",
                "SyslogPortTextBox", "SyslogFormatComboBox", "SyslogFramingComboBox", "SyslogServerThumbprintTextBox");
            Lock(DocumentTabUserControl, PolicyNames.RequireSecureSyslog, "SyslogUseTlsCheckBox");
            Lock(OCRTabUserControl, PolicyNames.OcrResolution, "OCRResolutionComboBox");
            Lock(PdfTabUserControl, PolicyNames.AccessibleDocument, "AccessibleDocumentCheckBox");
            Lock(PdfTabUserControl, PolicyNames.DocumentLanguage, "DocumentLanguageTextBox");
        }

        /// <summary>
        ///     The icon-only profile buttons need a text for screen readers and tooltips (WCAG 4.1.2).
        /// </summary>
        private void SetProfileButtonNames()
        {
            var translator = TranslationHelper.TranslatorInstance;
            SetButtonName(RenameProfileButton,
                translator.GetTranslation("ProfileSettingsWindow", "RenameProfileButtonName", "Rename profile"));
            SetButtonName(AddProfileButton,
                translator.GetTranslation("ProfileSettingsWindow", "AddProfileButtonName", "Add profile"));
            SetButtonName(DeleteProfileButton,
                translator.GetTranslation("ProfileSettingsWindow", "DeleteProfileButtonName", "Delete profile"));
        }

        private static void SetButtonName(System.Windows.Controls.Button button, string name)
        {
            AutomationProperties.SetName(button, name);
            button.ToolTip = name;
        }

        private static bool QueryDiscardUnsavedChanges()
        {
            var caption =
                TranslationHelper.TranslatorInstance.GetTranslation("ProfileSettingsWindow", "UnsavedChanges",
                    "Unsaved changes");
            var message = TranslationHelper.TranslatorInstance.GetTranslation("ProfileSettingsWindow",
                "ReallyWantToCancel",
                "Do you really want to cancel the settings and discard the changes?");

            var response = MessageWindow.ShowTopMost(message, caption, MessageWindowButtons.YesNo,
                MessageWindowIcon.Question);

            return response == MessageWindowResponse.Yes;
        }

        private bool QueryIgnoreDefectiveProfiles(ActionResultDict actionResultDict)
        {
            return DefectiveProfilesWindow.ShowDialogTopMost(actionResultDict);
        }

        private void ProfilesBoxUpdateLayout()
        {
            var item = ProfilesBox.SelectedItem;
            ProfilesBox.SelectedItem = null;
            ProfilesBox.SelectedItem = item;
        }

        private void ProfileSettingsWindow_OnClosing(object sender, CancelEventArgs e)
        {
            if (ViewModel.ButtonClickedToClose == ButtonClickedToClose.None)
                if (!ViewModel.CheckForClosingWindowAndRestoreTheSettings())
                {
                    e.Cancel = true;
                    return;
                }

            SettingsHelper.ApplySettings(Settings);
            SettingsHelper.SaveSettings();
        }

        private void HelpButton_Click(object sender, RoutedEventArgs e)
        {
            ShowUrlInBrowser(Urls.clawPDFWikiURL);
        }

        private void ShowUrlInBrowser(string url)
        {
            UrlLauncher.Open(url);
        }
    }
}