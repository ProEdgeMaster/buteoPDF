using System.Collections.Generic;
using System.IO;
using System.Windows;
using clawSoft.clawPDF.Core.Actions;
using clawSoft.clawPDF.Core.Helper;
using clawSoft.clawPDF.Core.Policies;
using clawSoft.clawPDF.Core.Settings;
using clawSoft.clawPDF.Shared.Helper;
using clawSoft.clawPDF.Shared.ViewModels.UserControls;
using clawSoft.clawPDF.Shared.Views;
using clawSoft.clawPDF.Shared.Views.ActionControls;
using NLog;

namespace clawSoft.clawPDF.Views.ActionControls
{
    internal partial class OutlookActionControl : ActionControl
    {
        private static readonly Logger _logger = LogManager.GetCurrentClassLogger();

        public OutlookActionControl()
        {
            InitializeComponent();

            DisplayName = TranslationHelper.Instance.TranslatorInstance.GetTranslation("OutlookActionSettings",
                "DisplayName", "Open in Outlook");
            Description = TranslationHelper.Instance.TranslatorInstance.GetTranslation("OutlookActionSettings",
                "Description",
                "Opens a new e-mail in Outlook with the documents already attached. You only have to add the recipient and send it.");
            TranslationHelper.Instance.TranslatorInstance.Translate(this);

            Loaded += (s, e) => LockIfManaged();
        }

        public override bool IsActionEnabled
        {
            get
            {
                if (CurrentProfile == null)
                    return false;
                return CurrentProfile.EmailOutlook.Enabled;
            }
            set => CurrentProfile.EmailOutlook.Enabled = value;
        }

        private EmailOutlook OutlookSettings
        {
            get
            {
                if (DataContext == null)
                    return null;
                return ((CurrentProfileViewModel)DataContext).CurrentProfile.EmailOutlook;
            }
        }

        private void LockIfManaged()
        {
            // the organisation sets the warning limit by Group Policy
            if (!PolicyManager.Current.IsManaged(PolicyNames.OutlookAttachmentWarningMb)) return;
            WarningLimitTextBox.IsEnabled = false;
            WarningLimitTextBox.Text = PolicyManager.Current.GetOutlookAttachmentWarningMb(0).ToString();
        }

        private void OutlookTestButton_OnClick(object sender, RoutedEventArgs e)
        {
            var translator = TranslationHelper.Instance.TranslatorInstance;
            const string section = "OutlookActionSettings";
            var caption = translator.GetTranslation(section, "CheckOutlook", "Open in Outlook");

            if (!OutlookAction.IsOutlookInstalled())
            {
                MessageWindow.ShowTopMost(
                    translator.GetTranslation(section, "NoOutlookFound",
                        "Outlook (classic) was not found. The default e-mail client is used instead, if there is one. The new Outlook for Windows cannot be used by other programs."),
                    caption, MessageWindowButtons.OK, MessageWindowIcon.Warning);
                return;
            }

            try
            {
                var folder = Path.Combine(Path.GetTempPath(), "ButeoPDF-Test", "OutlookTest");
                Directory.CreateDirectory(folder);
                var file = Path.Combine(folder, "ButeoPDF Outlook Test.pdf");
                File.WriteAllText(file, "");

                var recipients = new List<string>();
                foreach (var r in DirectoryUser.ReplaceTokens(OutlookSettings.Recipients ?? "").Replace(',', ';')
                             .Split(';'))
                    if (!string.IsNullOrWhiteSpace(r))
                        recipients.Add(r.Trim());

                if (!OutlookAction.TryOpenInOutlook(DirectoryUser.ReplaceTokens(OutlookSettings.Subject),
                        DirectoryUser.ReplaceTokens(OutlookSettings.Content), recipients, new List<string> { file },
                        DirectoryUser.ReplaceTokens(OutlookSettings.SendFrom ?? "").Trim(), out var error))
                    MessageWindow.ShowTopMost(
                        translator.GetTranslation(section, "OutlookFailed", "Outlook could not create the mail:") +
                        "\r\n\r\n" + error, caption, MessageWindowButtons.OK, MessageWindowIcon.Error);
            }
            catch (System.Exception ex)
            {
                _logger.Warn(ex, "Exception while creating the Outlook test mail");
            }
        }

        private void EditEmailTextButton_OnClick(object sender, RoutedEventArgs e)
        {
            var setEmailTextForm = new EditEmailTextWindow(false);
            setEmailTextForm.Subject = OutlookSettings.Subject;
            setEmailTextForm.Body = OutlookSettings.Content;

            if (setEmailTextForm.ShowDialog() == true)
            {
                OutlookSettings.Subject = setEmailTextForm.Subject;
                OutlookSettings.Content = setEmailTextForm.Body;
            }
        }
    }
}
