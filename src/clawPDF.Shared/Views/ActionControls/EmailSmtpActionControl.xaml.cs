using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;
using clawSoft.clawPDF.Core.Actions;
using clawSoft.clawPDF.Core.Jobs;
using clawSoft.clawPDF.Core.Policies;
using clawSoft.clawPDF.Core.Settings;
using clawSoft.clawPDF.Core.Settings.Enums;
using clawSoft.clawPDF.Shared.Helper;
using clawSoft.clawPDF.Shared.ViewModels;
using clawSoft.clawPDF.Shared.ViewModels.UserControls;
using NLog;

namespace clawSoft.clawPDF.Shared.Views.ActionControls
{
    public partial class EmailSmtpActionControl : ActionControl
    {
        public EmailSmtpActionControl(bool displayMailClientTextCheckbox)
        {
            DisplayMailClientTextCheckbox = displayMailClientTextCheckbox;
            InitializeComponent();

            DisplayName = TranslationHelper.Instance.TranslatorInstance.GetTranslation("SmtpEmailActionSettings",
                "DisplayName", "Send e-mail over SMTP");
            Description = TranslationHelper.Instance.TranslatorInstance.GetTranslation("SmtpEmailActionSettings",
                "Description",
                "The SMTP e-mail action allows to directly send files via e-mail without further user interaction. Notice: This action is intended for advanced users and requires careful attention as it can silently send the converted documents via e-mail to the configured recipients.");

            TranslationHelper.Instance.TranslatorInstance.Translate(this);

            FillChoices();
            AutomationProperties.SetName(AuthModeComboBox, AuthModeText.Text);
            AutomationProperties.SetName(SecurityComboBox, SecurityText.Text);

            Loaded += (s, e) => ApplyPolicyLocks();
            DataContextChanged += (s, e) => ApplyPolicyLocks();
        }

        private class Choice<T>
        {
            public string Name { get; set; }
            public T Value { get; set; }
        }

        private void FillChoices()
        {
            var translator = TranslationHelper.Instance.TranslatorInstance;
            const string section = "SmtpEmailActionSettings";

            AuthModeComboBox.ItemsSource = new List<Choice<SmtpAuthMode>>
            {
                new Choice<SmtpAuthMode>
                {
                    Value = SmtpAuthMode.Integrated,
                    Name = translator.GetTranslation(section, "AuthIntegrated",
                        "Windows sign-in (Kerberos, no password)")
                },
                new Choice<SmtpAuthMode>
                {
                    Value = SmtpAuthMode.Password,
                    Name = translator.GetTranslation(section, "AuthPassword", "User name and password")
                },
                new Choice<SmtpAuthMode>
                {
                    Value = SmtpAuthMode.Anonymous,
                    Name = translator.GetTranslation(section, "AuthAnonymous", "No sign-in (relay)")
                }
            };

            var security = new List<Choice<SmtpSecurity>>
            {
                new Choice<SmtpSecurity>
                {
                    Value = SmtpSecurity.StartTls,
                    Name = translator.GetTranslation(section, "SecurityStartTls", "STARTTLS (recommended, port 587)")
                },
                new Choice<SmtpSecurity>
                {
                    Value = SmtpSecurity.ImplicitTls,
                    Name = translator.GetTranslation(section, "SecurityImplicitTls", "TLS from the start (port 465)")
                }
            };

            // an organisation can forbid unencrypted SMTP: it is then not offered at all
            if (!PolicyManager.Current.IsFeatureDisabled(PolicyNames.RequireSecureSmtp))
                security.Add(new Choice<SmtpSecurity>
                {
                    Value = SmtpSecurity.None,
                    Name = translator.GetTranslation(section, "SecurityNone", "Not encrypted (port 25)")
                });

            SecurityComboBox.ItemsSource = security;
        }

        /// <summary>Locks the settings that the organisation enforces by Group Policy.</summary>
        private void ApplyPolicyLocks()
        {
            var policies = PolicyManager.Current;
            var any = false;

            void Lock(UIElement element, string policy)
            {
                if (!policies.IsSmtpLocked(policy)) return;
                element.IsEnabled = false;
                any = true;
            }

            Lock(ServerTextBox, PolicyNames.SmtpServer);
            Lock(PortTextBox, PolicyNames.SmtpPort);
            Lock(SecurityComboBox, PolicyNames.SmtpSecurity);
            Lock(AuthModeComboBox, PolicyNames.SmtpAuthMode);
            Lock(AddressTextBox, PolicyNames.SmtpSender);
            Lock(AllowNtlmCheckBox, PolicyNames.SmtpAllowNtlm);
            Lock(FallbackToPasswordCheckBox, PolicyNames.SmtpFallbackToPassword);

            ManagedText.Visibility = any ? Visibility.Visible : Visibility.Collapsed;
            UpdateAuthUi();
        }

        private void UpdateAuthUi()
        {
            // read the controls, not the profile: the binding updates the profile after the event
            var mode = AuthModeComboBox.SelectedValue is SmtpAuthMode selected
                ? selected
                : EmailSmtpSettings?.AuthMode ?? SmtpAuthMode.Password;
            var integrated = mode == SmtpAuthMode.Integrated;
            var needsPassword = mode == SmtpAuthMode.Password ||
                                integrated && FallbackToPasswordCheckBox.IsChecked == true;

            IntegratedPanel.Visibility = integrated ? Visibility.Visible : Visibility.Collapsed;
            UserNamePanel.Visibility = needsPassword ? Visibility.Visible : Visibility.Collapsed;
            SetPasswordButton.Visibility = needsPassword ? Visibility.Visible : Visibility.Collapsed;
        }

        private void AuthModeComboBox_OnSelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            UpdateAuthUi();
        }

        private void FallbackCheckBox_OnChanged(object sender, RoutedEventArgs e)
        {
            UpdateAuthUi();
        }

        private void SecurityComboBox_OnSelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            SecurityWarningText.Visibility = SecurityComboBox.SelectedValue is SmtpSecurity security &&
                                             security == SmtpSecurity.None
                ? Visibility.Visible
                : Visibility.Collapsed;

            var smtp = EmailSmtpSettings;
            if (smtp == null || !SecurityComboBox.IsEnabled) return;

            // follow the usual port of the chosen security while the port still has a usual value
            if (SecurityComboBox.SelectedValue is SmtpSecurity chosen && (smtp.Port == 25 || smtp.Port == 465 || smtp.Port == 587))
            {
                var port = chosen == SmtpSecurity.StartTls ? 587 : chosen == SmtpSecurity.ImplicitTls ? 465 : 25;
                if (smtp.Port != port && PortTextBox.IsEnabled) smtp.Port = port;
            }
        }

        private async void TestConnectionButton_OnClick(object sender, RoutedEventArgs e)
        {
            var translator = TranslationHelper.Instance.TranslatorInstance;
            const string section = "SmtpEmailActionSettings";
            var caption = translator.GetTranslation(section, "TestConnection", "Test connection");
            var smtp = EmailSmtpSettings.Copy();

            var password = Password;
            if (smtp.AuthMode == SmtpAuthMode.Password && string.IsNullOrEmpty(password))
            {
                var pwWindow = new SmtpPasswordWindow(SmtpPasswordMiddleButton.None, smtp.Address, smtp.Recipients);
                if (pwWindow.ShowDialogTopMost() != SmtpPasswordResponse.OK) return;
                password = pwWindow.SmtpPassword;
            }

            Mouse.OverrideCursor = Cursors.Wait;
            SmtpTestResult result;
            try
            {
                result = await Task.Run(() => SmtpMailAction.TestConnection(smtp, password));
            }
            finally
            {
                Mouse.OverrideCursor = null;
            }

            if (result.Success)
                MessageWindow.ShowTopMost(
                    translator.GetFormattedTranslation(section, "TestConnectionOk",
                        "The connection to the server works. Signed in with: {0}.", result.Method),
                    caption, MessageWindowButtons.OK, MessageWindowIcon.Info);
            else
                MessageWindow.ShowTopMost(
                    translator.GetTranslation(section, "TestConnectionFailed", "The connection failed:") +
                    "\r\n\r\n" + result.Detail,
                    caption, MessageWindowButtons.OK, MessageWindowIcon.Error);
        }

        public EmailSmtpActionControl() : this(true)
        {
        }

        public bool DisplayMailClientTextCheckbox { get; set; }

        public override bool IsActionEnabled
        {
            get
            {
                if (CurrentProfile == null)
                    return false;
                return CurrentProfile.EmailSmtp.Enabled;
            }
            set => CurrentProfile.EmailSmtp.Enabled = value;
        }

        private EmailSmtp EmailSmtpSettings
        {
            get
            {
                if (DataContext == null)
                    return null;
                return ((ActionsTabViewModel)DataContext).CurrentProfile.EmailSmtp;
            }
        }

        private string Password
        {
            get
            {
                if (DataContext == null)
                    return null;
                return ((ActionsTabViewModel)DataContext).CurrentProfile.EmailSmtp.Password;
            }
            set => ((ActionsTabViewModel)DataContext).CurrentProfile.EmailSmtp.Password = value;
        }

        private void EditMailTextButton_OnClick(object sender, RoutedEventArgs e)
        {
            var setEmailTextForm = new EditEmailTextWindow(EmailSmtpSettings.AddSignature);
            setEmailTextForm.Subject = EmailSmtpSettings.Subject;
            setEmailTextForm.Body = EmailSmtpSettings.Content;

            if (setEmailTextForm.ShowDialog() == true)
            {
                EmailSmtpSettings.Subject = setEmailTextForm.Subject;
                EmailSmtpSettings.Content = setEmailTextForm.Body;
                EmailSmtpSettings.AddSignature = setEmailTextForm.AddSignature;
            }
        }

        private void SetPasswordButton_OnClick(object sender, RoutedEventArgs e)
        {
            var pwWindow = new SmtpPasswordWindow(SmtpPasswordMiddleButton.Remove);
            pwWindow.SmtpPassword = Password;

            pwWindow.ShowDialogTopMost();

            if (pwWindow.Response == SmtpPasswordResponse.OK)
                Password = pwWindow.SmtpPassword;
            else if (pwWindow.Response == SmtpPasswordResponse.Remove) Password = "";
        }

        private void SendTestMailButton_OnClick(object sender, RoutedEventArgs e)
        {
            var smtpMailAction = new SmtpMailAction(MailSignatureHelper.ComposeMailSignature(CurrentProfile.EmailSmtp));

            var currentProfile = ((ActionsTabViewModel)DataContext).CurrentProfile.Copy();

            #region check profile

            var result = smtpMailAction.Check(currentProfile);
            if (!result.Success)
            {
                var caption = TranslationHelper.Instance.TranslatorInstance.GetTranslation("SmtpEmailActionSettings",
                    "SendTestMail", "Send test mail");
                var message = ErrorCodeInterpreter.GetFirstErrorText(result, true);
                MessageWindow.ShowTopMost(message, caption, MessageWindowButtons.OK, MessageWindowIcon.Error);
                return;
            }

            #endregion check profile

            #region create job

            var tempFolder = Path.GetTempPath();
            var tmpTestFolder = Path.Combine(tempFolder, "ButeoPDFTest\\SendSmtpTestmail");
            Directory.CreateDirectory(tmpTestFolder);
            var tmpInfFile = Path.Combine(tmpTestFolder, "SmtpTest.inf");

            var sb = new StringBuilder();
            sb.AppendLine("[1]");
            sb.AppendLine("SessionId=1");
            sb.AppendLine("WinStation=Console");
            sb.AppendLine("UserName=SampleUser1234");
            sb.AppendLine("ClientComputer=\\PC1");
            sb.AppendLine("PrinterName=ButeoPDF");
            sb.AppendLine("JobId=1");
            sb.AppendLine("DocumentTitle=SmtpTest");
            sb.AppendLine("");

            File.WriteAllText(tmpInfFile, sb.ToString(), Encoding.GetEncoding("Unicode"));

            var jobTranslations = new JobTranslations();
            jobTranslations.EmailSignature = MailSignatureHelper.ComposeMailSignature(true);

            var tempFolderProvider = new StaticTempFolderProvider(Path.Combine(Path.GetTempPath(), "ButeoPDF"));

            var job = new GhostscriptJob(new JobInfo(tmpInfFile), new ConversionProfile(), tempFolderProvider,
                jobTranslations);

            job.Profile = currentProfile;

            #endregion create job

            #region add password

            if (currentProfile.EmailSmtp.AuthMode == SmtpAuthMode.Password && string.IsNullOrEmpty(Password))
            {
                var pwWindow = new SmtpPasswordWindow(SmtpPasswordMiddleButton.None, currentProfile.EmailSmtp.Address,
                    currentProfile.EmailSmtp.Recipients);
                if (pwWindow.ShowDialogTopMost() != SmtpPasswordResponse.OK)
                {
                    Directory.Delete(tmpTestFolder, true);
                    return;
                }

                job.Passwords.SmtpPassword = pwWindow.SmtpPassword;
            }
            else
            {
                job.Passwords.SmtpPassword = Password;
            }

            #endregion add password

            #region add testfile

            var testFile = Path.Combine(tmpTestFolder, "testfile.txt");
            File.WriteAllText(testFile, @"ButeoPDF", Encoding.GetEncoding("Unicode"));
            job.OutputFiles.Add(testFile);

            #endregion add testfile

            LogManager.GetCurrentClassLogger().Info("Send test mail over smtp.");
            result = smtpMailAction.ProcessJob(job);
            Directory.Delete(tmpTestFolder, true);

            if (!result.Success)
            {
                var caption = TranslationHelper.Instance.TranslatorInstance.GetTranslation("SmtpEmailActionSettings",
                    "SendTestMail",
                    "Send test mail");
                var message = ErrorCodeInterpreter.GetFirstErrorText(result, true);
                MessageWindow.ShowTopMost(message, caption, MessageWindowButtons.OK, MessageWindowIcon.Error);
            }
            else
            {
                var caption = TranslationHelper.Instance.TranslatorInstance.GetTranslation("SmtpEmailActionSettings",
                    "SendTestMail", "Send test mail");
                var message = TranslationHelper.Instance.TranslatorInstance.GetFormattedTranslation(
                    "SmtpEmailActionSettings", "TestMailSent",
                    "Test mail sent to {0}.", job.Profile.EmailSmtp.Recipients);
                MessageWindow.ShowTopMost(message, caption, MessageWindowButtons.OK, MessageWindowIcon.Info);
            }
        }
    }

    internal class StaticTempFolderProvider : ITempFolderProvider
    {
        public StaticTempFolderProvider(string tempFolder)
        {
            TempFolder = tempFolder;
        }

        public string TempFolder { get; }
    }
}
