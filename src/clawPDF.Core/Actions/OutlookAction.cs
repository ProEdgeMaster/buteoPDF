using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using clawSoft.clawPDF.Core.Helper;
using clawSoft.clawPDF.Core.Jobs;
using clawSoft.clawPDF.Core.Policies;
using clawSoft.clawPDF.Core.Settings;
using clawSoft.clawPDF.Mail;
using NLog;

namespace clawSoft.clawPDF.Core.Actions
{
    /// <summary>
    ///     Opens a new, unsent e-mail in Outlook (classic) with the converted documents attached. The user adds the
    ///     recipient, reviews the mail and sends it. Outlook is driven through COM, so the account, the signature and
    ///     the window come from Outlook itself; if Outlook is not installed the default MAPI client is used.
    /// </summary>
    public class OutlookAction : IAction
    {
        private const int ActionId = 19;
        private const int OlMailItem = 0;
        private const int OlFormatHtml = 2;
        private const int OlTo = 1;
        private const int OlByValue = 1;
        private static readonly Logger Logger = LogManager.GetCurrentClassLogger();
        private readonly IEmailClientFactory _emailClientFactory;

        public OutlookAction() : this(new EmailClientFactory())
        {
        }

        public OutlookAction(IEmailClientFactory emailClientFactory)
        {
            _emailClientFactory = emailClientFactory;
        }

        /// <summary>
        ///     Asked when the attachments are larger than the warning limit: (size in MB, limit in MB) -> continue?
        ///     Set by the user interface; without it (automatic jobs) the mail is opened and the size is only logged.
        /// </summary>
        public static Func<double, int, bool> ConfirmLargeAttachments { get; set; }

        public ActionResult ProcessJob(IJob job)
        {
            try
            {
                Logger.Info("Launched Outlook e-mail action");
                var settings = job.Profile.EmailOutlook;

                var files = job.OutputFiles.ToList();
                var limitMb = PolicyManager.Current.GetOutlookAttachmentWarningMb(settings.AttachmentWarningMb);
                var sizeMb = files.Where(File.Exists).Sum(f => new FileInfo(f).Length) / 1048576.0;
                if (limitMb > 0 && sizeMb > limitMb)
                {
                    Logger.Warn("The attachments are {0:0.0} MB, more than the warning limit of {1} MB", sizeMb, limitMb);
                    var confirm = ConfirmLargeAttachments;
                    if (confirm != null && !confirm(sizeMb, limitMb))
                    {
                        Logger.Info("The user canceled because of the size of the attachments");
                        return new ActionResult(ActionId, 102);
                    }
                }

                SaveCopy(job, settings, files);

                var sendFrom = ReplaceTokens(job, settings.SendFrom).Trim();
                var subject = ReplaceTokens(job, settings.Subject);
                var body = ReplaceTokens(job, settings.Content);
                var recipients = ReplaceTokens(job, settings.Recipients).Replace(',', ';').Split(';')
                    .Select(r => r.Trim()).Where(r => r.Length > 0).ToList();

                string error;
                switch (OpenInOutlook(subject, body, recipients, files, sendFrom, out error))
                {
                    case OutlookResult.Opened:
                        Logger.Info("Done opening the mail in Outlook");
                        return new ActionResult();
                    case OutlookResult.Failed:
                        Logger.Error("Outlook could not create the mail: " + error);
                        return new ActionResult(ActionId, 100);
                }

                // Outlook (classic) is not installed: the default MAPI client is the next best thing
                Logger.Warn("Outlook is not available, trying the default e-mail client");
                return OpenInMapiClient(subject, body, recipients, files);
            }
            catch (Exception ex)
            {
                Logger.Error("Exception in Outlook e-mail action \r\n" + ex.Message);
                return new ActionResult(ActionId, 999);
            }
        }

        /// <summary>True if Outlook (classic) can be driven through COM on this computer.</summary>
        public static bool IsOutlookInstalled()
        {
            return Type.GetTypeFromProgID("Outlook.Application") != null;
        }

        /// <summary>
        ///     Keeps a copy of the documents in the folder of the profile, so they are not lost if the mail is
        ///     discarded. Outlook copies the attachments itself, so a failure here never stops the mail.
        /// </summary>
        private static void SaveCopy(IJob job, EmailOutlook settings, IList<string> files)
        {
            if (string.IsNullOrWhiteSpace(settings.SaveCopyFolder)) return;

            try
            {
                var folder = Environment.ExpandEnvironmentVariables(ReplaceTokens(job, settings.SaveCopyFolder).Trim());
                Directory.CreateDirectory(folder);

                foreach (var file in files.Where(File.Exists))
                {
                    var name = Path.GetFileNameWithoutExtension(file);
                    var extension = Path.GetExtension(file);
                    var target = Path.Combine(folder, name + extension);
                    for (var i = 2; File.Exists(target); i++)
                        target = Path.Combine(folder, name + " (" + i + ")" + extension);

                    File.Copy(file, target);
                    Logger.Debug("Kept a copy of {0} in {1}", file, target);
                }
            }
            catch (Exception ex)
            {
                Logger.Warn(ex, "The copy of the documents could not be kept");
            }
        }

        private static string ReplaceTokens(IJob job, string text)
        {
            return job.TokenReplacer.ReplaceTokens(DirectoryUser.ReplaceTokens(text ?? ""));
        }

        private ActionResult OpenInMapiClient(string subject, string body, IList<string> recipients,
            IList<string> files)
        {
            var client = _emailClientFactory.CreateEmailClient();
            if (client == null)
            {
                Logger.Error("No compatible e-mail client installed");
                return new ActionResult(ActionId, 101);
            }

            var message = new Email { Subject = subject, Body = body };
            foreach (var recipient in recipients) message.To.Add(recipient);
            foreach (var file in files) message.Attachments.Add(new Attachment(file));

            if (!client.ShowEmailClient(message))
            {
                Logger.Warn("Could not start e-mail client");
                return new ActionResult(ActionId, 100);
            }

            return new ActionResult();
        }

        private enum OutlookResult
        {
            Opened,
            NotInstalled,
            Failed
        }

        /// <summary>COM calls run on their own STA thread so they work from any job thread.</summary>
        public static bool TryOpenInOutlook(string subject, string body, IList<string> recipients,
            IList<string> files, string sendFrom, out string error)
        {
            return OpenInOutlook(subject, body, recipients, files, sendFrom, out error) == OutlookResult.Opened;
        }

        private static OutlookResult OpenInOutlook(string subject, string body, IList<string> recipients,
            IList<string> files, string sendFrom, out string error)
        {
            var result = OutlookResult.Failed;
            string failure = null;

            var thread = new Thread(() =>
            {
                try
                {
                    result = CreateMail(subject, body, recipients, files, sendFrom);
                }
                catch (Exception ex)
                {
                    failure = ex.Message;
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.IsBackground = true;
            thread.Start();

            if (!thread.Join(TimeSpan.FromSeconds(90)))
            {
                error = "Outlook did not answer within 90 seconds";
                return OutlookResult.Failed;
            }

            error = failure;
            return failure != null ? OutlookResult.Failed : result;
        }

        private static OutlookResult CreateMail(string subject, string body, IList<string> recipients,
            IList<string> files, string sendFrom)
        {
            var outlookType = Type.GetTypeFromProgID("Outlook.Application");
            if (outlookType == null) return OutlookResult.NotInstalled;

            dynamic application;
            try
            {
                application = Marshal.GetActiveObject("Outlook.Application");
            }
            catch (COMException)
            {
                application = Activator.CreateInstance(outlookType);
            }

            dynamic mail = application.CreateItem(OlMailItem);
            dynamic inspector = null;
            try
            {
                mail.Subject = subject ?? "";

                if (!string.IsNullOrEmpty(sendFrom)) SetSender(application, mail, sendFrom);

                // opening the inspector first lets Outlook add the signature of the default account
                inspector = mail.GetInspector;

                if (!string.IsNullOrWhiteSpace(body)) InsertBody(mail, body);

                foreach (var recipient in recipients)
                {
                    dynamic added = mail.Recipients.Add(recipient);
                    added.Type = OlTo;
                }

                foreach (var file in files) mail.Attachments.Add(file, OlByValue);

                // not modal: the job goes on while the user writes the mail
                mail.Display(false);
                try
                {
                    inspector.Activate();
                }
                catch (COMException)
                {
                    // the window is open, only the focus failed
                }

                return OutlookResult.Opened;
            }
            finally
            {
                if (inspector != null) Marshal.ReleaseComObject(inspector);
                Marshal.ReleaseComObject(mail);
            }
        }

        /// <summary>
        ///     Sends from an account of the Outlook profile with this address; a shared mailbox that is not an account
        ///     is used "on behalf of" (the user needs the permission on the mailbox).
        /// </summary>
        private static void SetSender(dynamic application, dynamic mail, string address)
        {
            try
            {
                foreach (var account in application.Session.Accounts)
                    if (string.Equals((string)account.SmtpAddress, address, StringComparison.OrdinalIgnoreCase))
                    {
                        mail.SendUsingAccount = account;
                        Logger.Debug("The mail is sent with the Outlook account {0}", address);
                        return;
                    }

                mail.SentOnBehalfOfName = address;
                Logger.Debug("No Outlook account {0}, the mail is sent on behalf of it", address);
            }
            catch (Exception ex)
            {
                // the default account is used; the user sees the sender in the open mail and can change it
                Logger.Warn(ex, "The sender {0} could not be set", address);
            }
        }

        private static void InsertBody(dynamic mail, string body)
        {
            string html = null;
            if ((int)mail.BodyFormat == OlFormatHtml) html = mail.HTMLBody as string;

            if (!string.IsNullOrEmpty(html))
            {
                var encoded = "<p>" + WebUtility.HtmlEncode(body).Replace("\r\n", "\n").Replace("\n", "<br>") + "</p>";
                var bodyTag = Regex.Match(html, "<body[^>]*>", RegexOptions.IgnoreCase);
                mail.HTMLBody = bodyTag.Success
                    ? html.Insert(bodyTag.Index + bodyTag.Length, encoded)
                    : encoded + html;
            }
            else
            {
                mail.Body = body + "\r\n\r\n" + (mail.Body as string ?? "");
            }
        }
    }
}
