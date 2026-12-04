using System;
using System.Collections.Generic;
using clawSoft.clawPDF.Core.Actions.Smtp;
using clawSoft.clawPDF.Core.Helper;
using clawSoft.clawPDF.Core.Jobs;
using clawSoft.clawPDF.Core.Policies;
using clawSoft.clawPDF.Core.Settings;
using clawSoft.clawPDF.Core.Settings.Enums;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;
using NLog;

namespace clawSoft.clawPDF.Core.Actions
{
    public class SmtpMailAction : IAction, ICheckable
    {
        private const int ActionId = 15;
        private const int ConnectionTimeoutMs = 30000;
        private static readonly Logger Logger = LogManager.GetCurrentClassLogger();
        private readonly string _signatureText;

        public SmtpMailAction(string signatureText)
        {
            _signatureText = signatureText;
        }

        /// <summary>
        ///     Sends the created files using SMTP
        /// </summary>
        /// <param name="job"></param>
        /// <returns>An ActionResult to determine the success and a list of errors</returns>
        public ActionResult ProcessJob(IJob job)
        {
            Logger.Debug("Launched smtp mail action");
            try
            {
                var result = SendMailOverSmtp(job);
                return result;
            }
            catch (Exception ex)
            {
                Logger.Error("Exception in smtp mail action:\r\n" + ex.Message);
                return new ActionResult(ActionId, 999);
            }
        }

        public ActionResult Check(ConversionProfile profile)
        {
            var actionResult = new ActionResult();
            var smtp = profile.EmailSmtp;

            if (smtp.Enabled)
            {
                if (string.IsNullOrEmpty(smtp.Address))
                {
                    Logger.Error("No SMTP email address is specified.");
                    actionResult.Add(ActionId, 100);
                }

                if (string.IsNullOrEmpty(smtp.Server))
                {
                    Logger.Error("No SMTP host is specified.");
                    actionResult.Add(ActionId, 102);
                }

                if (smtp.Port < 1 || smtp.Port > 65535)
                {
                    Logger.Error("Invalid SMTP port.");
                    actionResult.Add(ActionId, 103);
                }

                // a user name is only needed for the password; Kerberos and relays do not use one
                if (smtp.AuthMode == SmtpAuthMode.Password && string.IsNullOrEmpty(smtp.UserName))
                {
                    Logger.Error("No SMTP UserName is specified.");
                    actionResult.Add(ActionId, 104);
                }

                if (profile.AutoSave.Enabled && smtp.AuthMode == SmtpAuthMode.Password &&
                    string.IsNullOrEmpty(smtp.Password))
                {
                    Logger.Error("No SMTP password for automatic saving.");
                    actionResult.Add(ActionId, 110);
                }
            }

            return actionResult;
        }

        public event EventHandler<QueryPasswordEventArgs> QueryRetypeSmtpPassword;

        /// <summary>
        ///     Connects and signs in as a mail would be sent, without sending anything. Used by the "Test connection"
        ///     button of the settings window.
        /// </summary>
        /// <param name="smtp">The settings to test (the policy is applied to a copy).</param>
        /// <param name="password">The password for password authentication, can be empty.</param>
        public static SmtpTestResult TestConnection(EmailSmtp smtp, string password)
        {
            var settings = smtp.Copy();
            PolicyManager.Current.ApplyTo(settings);

            if (string.IsNullOrWhiteSpace(settings.Server) || settings.Port < 1 || settings.Port > 65535)
                return new SmtpTestResult { Success = false, Detail = "No SMTP server or an invalid port is specified." };

            var failures = new List<string>();
            foreach (var method in BuildMethods(settings, !string.IsNullOrEmpty(password)))
                using (var client = new MailKit.Net.Smtp.SmtpClient())
                {
                    try
                    {
                        ConnectAndAuthenticate(client, settings, method, password);
                        var used = Describe(method);
                        try
                        {
                            client.Disconnect(true);
                        }
                        catch (Exception)
                        {
                            // the test already worked
                        }

                        return new SmtpTestResult { Success = true, Method = used };
                    }
                    catch (Exception ex)
                    {
                        Logger.Warn("SMTP test with {0} failed: {1}", Describe(method), ex.Message);
                        failures.Add(Describe(method) + ": " + ex.Message);
                    }
                }

            return new SmtpTestResult { Success = false, Detail = string.Join(Environment.NewLine, failures) };
        }

        private ActionResult SendMailOverSmtp(IJob job)
        {
            var actionResult = Check(job.Profile);
            if (!actionResult)
            {
                Logger.Error("Canceled SMTP mail action.");
                return actionResult;
            }

            // an organisation can force the server, the security and the sign-in mode
            PolicyManager.Current.ApplyTo(job.Profile.EmailSmtp);
            var smtp = job.Profile.EmailSmtp;

            var password = job.Passwords.SmtpPassword;
            if (smtp.AuthMode == SmtpAuthMode.Password && string.IsNullOrEmpty(password))
            {
                Logger.Error("SendMailOverSmtp canceled. Action launched without Password.");
                return new ActionResult(ActionId, 105);
            }

            var sender = ReplaceTokens(job, smtp.Address).Trim();
            if (string.IsNullOrEmpty(sender))
            {
                Logger.Error("No SMTP email address is specified.");
                return new ActionResult(ActionId, 100);
            }

            var recipients = ReplaceTokens(job, smtp.Recipients ?? "").Replace(';', ',').Trim();
            if (string.IsNullOrEmpty(recipients))
            {
                Logger.Error("No SMTP email recipients are specified.");
                return new ActionResult(ActionId, 101);
            }

            MimeMessage message;
            try
            {
                message = CreateMessage(job, sender, recipients);
            }
            catch (FormatException ex)
            {
                Logger.Error("A mail address is not valid:\r\n" + ex.Message);
                return new ActionResult(ActionId, 106);
            }

            using (message)
            {
                // the body is not logged: it can contain document names and other personal data
                Logger.Debug("Created new Mail"
                             + "\r\nFrom: " + message.From
                             + "\r\nTo: " + message.To
                             + "\r\nSubject: " + message.Subject
                             + "\r\nAttachments: " + job.OutputFiles.Count);

                return SendEmail(job, message, password);
            }
        }

        private static string ReplaceTokens(IJob job, string text)
        {
            // <UserEmail>, <UserUPN> and <UserDisplayName> first: the job does not know them
            return job.TokenReplacer.ReplaceTokens(DirectoryUser.ReplaceTokens(text));
        }

        private MimeMessage CreateMessage(IJob job, string sender, string recipients)
        {
            var smtp = job.Profile.EmailSmtp;
            var message = new MimeMessage();
            message.From.Add(MailboxAddress.Parse(sender));
            message.To.AddRange(InternetAddressList.Parse(recipients));
            message.Subject = ReplaceTokens(job, smtp.Subject);

            var body = ReplaceTokens(job, smtp.Content);
            if (smtp.AddSignature) body += _signatureText;

            var builder = new BodyBuilder { TextBody = body };
            var i = 1;
            foreach (var file in job.OutputFiles)
            {
                builder.Attachments.Add(file);
                Logger.Debug("Attachement " + i + "/" + job.OutputFiles.Count + ":" + file);
                i++;
            }

            message.Body = builder.ToMessageBody();
            return message;
        }

        private ActionResult SendEmail(IJob job, MimeMessage message, string password)
        {
            var smtp = job.Profile.EmailSmtp;
            var authenticationFailed = false;

            foreach (var method in BuildMethods(smtp, !string.IsNullOrEmpty(password)))
                using (var client = new MailKit.Net.Smtp.SmtpClient())
                {
                    try
                    {
                        ConnectAndAuthenticate(client, smtp, method, password);
                    }
                    catch (Exception ex) when (IsAuthenticationProblem(ex))
                    {
                        Logger.Warn("Could not authorize to host with {0}.\r\n{1}", Describe(method), ex.Message);
                        authenticationFailed = true;
                        continue; // the next method in the chain, if there is one
                    }
                    catch (Exception ex)
                    {
                        Logger.Error("Could not connect to the SMTP server:\r\n" + ex.Message);
                        return new ActionResult(ActionId, 109);
                    }

                    var result = Send(client, message);
                    try
                    {
                        client.Disconnect(true);
                    }
                    catch (Exception)
                    {
                        // the mail was already sent
                    }

                    return result;
                }

            if (!authenticationFailed) return new ActionResult(ActionId, 109);

            // the password is wrong or missing: ask again, like in earlier versions
            if (smtp.AuthMode != SmtpAuthMode.Password && !smtp.FallbackToPassword)
            {
                Logger.Error("SendMailOverSmtp canceled. The server did not accept the integrated sign-in.");
                return new ActionResult(ActionId, 107);
            }

            if (QueryRetypeSmtpPassword == null)
            {
                Logger.Error("SendMailOverSmtp canceled. No Retype Smtp Password specified.");
                return new ActionResult(ActionId, 107);
            }

            var queryPassword = new QueryPasswordEventArgs(job);
            QueryRetypeSmtpPassword(this, queryPassword);

            if (!queryPassword.Cancel)
                return SendEmail(job, message, job.Passwords.SmtpPassword);

            Logger.Warn("User canceled setting SMTP e-mail Password, SendMailOverSmtp canceled");
            return new ActionResult(ActionId, 108);
        }

        private static ActionResult Send(MailKit.Net.Smtp.SmtpClient client, MimeMessage message)
        {
            try
            {
                client.Send(message);
                return new ActionResult();
            }
            catch (SmtpCommandException ex) when (ex.ErrorCode == SmtpErrorCode.RecipientNotAccepted ||
                                                  ex.ErrorCode == SmtpErrorCode.SenderNotAccepted)
            {
                Logger.Error("The message could not be delivered to one or more of the recipients\r\n" + ex.Message);
                return new ActionResult(ActionId, 106);
            }
            catch (Exception ex)
            {
                Logger.Error("Exception while sending mail over smtp:\r\n" + ex.Message);
                return new ActionResult(ActionId, 109);
            }
        }

        private enum Method
        {
            Anonymous,
            Password,
            Kerberos,
            Ntlm
        }

        /// <summary>The sign-in methods to try, in order: Kerberos, then NTLM if allowed, then the password.</summary>
        private static List<Method> BuildMethods(EmailSmtp smtp, bool hasPassword)
        {
            var methods = new List<Method>();
            switch (smtp.AuthMode)
            {
                case SmtpAuthMode.Anonymous:
                    methods.Add(Method.Anonymous);
                    break;
                case SmtpAuthMode.Integrated:
                    methods.Add(Method.Kerberos);
                    if (smtp.AllowNtlm) methods.Add(Method.Ntlm);
                    if (smtp.FallbackToPassword && hasPassword && !string.IsNullOrEmpty(smtp.UserName))
                        methods.Add(Method.Password);
                    break;
                default:
                    methods.Add(Method.Password);
                    break;
            }

            return methods;
        }

        private static string Describe(Method method)
        {
            switch (method)
            {
                case Method.Kerberos: return "Kerberos (integrated Windows authentication)";
                case Method.Ntlm: return "NTLM (integrated Windows authentication)";
                case Method.Password: return "user name and password";
                default: return "no authentication";
            }
        }

        private static bool IsAuthenticationProblem(Exception ex)
        {
            return ex is AuthenticationException || ex is SaslException ||
                   ex is SmtpCommandException command && command.ErrorCode == SmtpErrorCode.UnexpectedStatusCode &&
                   (int)command.StatusCode >= 530 && (int)command.StatusCode <= 535;
        }

        private static void ConnectAndAuthenticate(MailKit.Net.Smtp.SmtpClient client, EmailSmtp smtp, Method method,
            string password)
        {
            client.Timeout = ConnectionTimeoutMs;

            var options = SecureSocketOptions.None;
            if (smtp.Security == SmtpSecurity.StartTls) options = SecureSocketOptions.StartTls;
            else if (smtp.Security == SmtpSecurity.ImplicitTls) options = SecureSocketOptions.SslOnConnect;

            Logger.Debug("Connecting to {0}:{1} ({2}) with {3}", smtp.Server, smtp.Port, smtp.Security, Describe(method));
            client.Connect(smtp.Server, smtp.Port, options);

            switch (method)
            {
                case Method.Anonymous:
                    return;

                case Method.Password:
                    client.Authenticate(smtp.UserName, password);
                    return;

                case Method.Kerberos:
                    Authenticate(client, new SaslMechanismGssapi(smtp.Server));
                    return;

                case Method.Ntlm:
                    Authenticate(client, new SaslMechanismSspiNtlm(smtp.Server));
                    return;
            }
        }

        private static void Authenticate(MailKit.Net.Smtp.SmtpClient client, SaslMechanism mechanism)
        {
            try
            {
                if (!client.AuthenticationMechanisms.Contains(mechanism.MechanismName))
                    throw new AuthenticationException("The server does not offer " + mechanism.MechanismName +
                                                      " authentication.");

                client.Authenticate(mechanism);
            }
            finally
            {
                mechanism.Reset();
            }
        }
    }

    /// <summary>The outcome of "Test connection".</summary>
    public class SmtpTestResult
    {
        public bool Success { get; set; }

        /// <summary>How the sign-in worked, for example "Kerberos (integrated Windows authentication)".</summary>
        public string Method { get; set; }

        /// <summary>What went wrong, one line per method that was tried.</summary>
        public string Detail { get; set; }
    }
}
