using System;
using System.Globalization;
using System.Text;
using clawSoft.clawPDF.Core.Settings.Enums;
using pdfforge.DataStorage;

// Custom Code starts here
// START_CUSTOM_SECTION:INCLUDES
// END_CUSTOM_SECTION:INCLUDES
// Custom Code ends here. Do not edit below

// ! This file is generated automatically.
// ! Do not edit it outside the sections for custom code.
// ! These changes will be deleted during the next generation run

namespace clawSoft.clawPDF.Core.Settings
{
    /// <summary>
    ///     Sends a mail without user interaction through SMTP
    /// </summary>
    public class EmailSmtp
    {
        /// <summary>
        ///     Password that is used to authenticate at the server
        /// </summary>
        private string _password;

        public EmailSmtp()
        {
            Init();
        }

        /// <summary>
        ///     Add the clawPDF signature to the mail
        /// </summary>
        public bool AddSignature { get; set; }

        /// <summary>
        ///     E-mail address that is displayed as sender
        /// </summary>
        public string Address { get; set; }

        /// <summary>
        ///     How to authenticate at the server: password, integrated Windows authentication (Kerberos) or none
        /// </summary>
        public SmtpAuthMode AuthMode { get; set; }

        /// <summary>
        ///     If integrated authentication does not work, authenticate with user name and password instead
        /// </summary>
        public bool FallbackToPassword { get; set; }

        /// <summary>
        ///     Integrated authentication may fall back from Kerberos to NTLM (NTLM is weaker and off by default)
        /// </summary>
        public bool AllowNtlm { get; set; }

        /// <summary>
        ///     How the connection to the server is protected: not at all, STARTTLS or implicit TLS
        /// </summary>
        public SmtpSecurity Security { get; set; }

        /// <summary>
        ///     Body text of the mail
        /// </summary>
        public string Content { get; set; }

        /// <summary>
        ///     If true, this action will be executed
        /// </summary>
        public bool Enabled { get; set; }

        public string Password
        {
            get
            {
                try
                {
                    return Data.Decrypt(_password);
                }
                catch
                {
                    return "";
                }
            }
            set => _password = Data.Encrypt(value);
        }

        /// <summary>
        ///     SMTP server port
        /// </summary>
        public int Port { get; set; }

        /// <summary>
        ///     The list of receipients of the E-mail, i.e. info@someone.com; me@mywebsite.org
        /// </summary>
        public string Recipients { get; set; }

        /// <summary>
        ///     If true, the body of the EmailClient action will be used
        /// </summary>
        public bool SameTextAsClientMail { get; set; }

        /// <summary>
        ///     Hostname or IP address of the SMTP server
        /// </summary>
        public string Server { get; set; }

        /// <summary>
        ///     If true, the connection will be encrypted with SSL (must be supported by the server)
        /// </summary>
        public bool Ssl
        {
            get => Security != SmtpSecurity.None;
            set
            {
                if (!value) Security = SmtpSecurity.None;
                else if (Security == SmtpSecurity.None) Security = SmtpSecurity.StartTls;
            }
        }

        /// <summary>
        ///     Subject line of the E-mail
        /// </summary>
        public string Subject { get; set; }

        /// <summary>
        ///     User name that is used to authenticate at the server
        /// </summary>
        public string UserName { get; set; }

        private void Init()
        {
            AddSignature = true;
            Address = "";
            Content = "";
            Enabled = false;
            AuthMode = SmtpAuthMode.Password;
            FallbackToPassword = true;
            AllowNtlm = false;
            Security = SmtpSecurity.None;
            Password = "";
            Port = 25;
            Recipients = "";
            SameTextAsClientMail = false;
            Server = "";
            Subject = "";
            UserName = "";
        }

        public void ReadValues(Data data, string path)
        {
            try
            {
                AddSignature = bool.Parse(data.GetValue(@"" + path + @"AddSignature"));
            }
            catch
            {
                AddSignature = true;
            }

            try
            {
                Address = Data.UnescapeString(data.GetValue(@"" + path + @"Address"));
            }
            catch
            {
                Address = "";
            }

            try
            {
                Content = Data.UnescapeString(data.GetValue(@"" + path + @"Content"));
            }
            catch
            {
                Content = "";
            }

            try
            {
                Enabled = bool.Parse(data.GetValue(@"" + path + @"Enabled"));
            }
            catch
            {
                Enabled = false;
            }

            _password = data.GetValue(@"" + path + @"Password");
            try
            {
                Port = int.Parse(data.GetValue(@"" + path + @"Port"), CultureInfo.InvariantCulture);
            }
            catch
            {
                Port = 25;
            }

            try
            {
                Recipients = Data.UnescapeString(data.GetValue(@"" + path + @"Recipients"));
            }
            catch
            {
                Recipients = "";
            }

            try
            {
                SameTextAsClientMail = bool.Parse(data.GetValue(@"" + path + @"SameTextAsClientMail"));
            }
            catch
            {
                SameTextAsClientMail = false;
            }

            try
            {
                Server = Data.UnescapeString(data.GetValue(@"" + path + @"Server"));
            }
            catch
            {
                Server = "";
            }

            try
            {
                AuthMode = (SmtpAuthMode)Enum.Parse(typeof(SmtpAuthMode), data.GetValue(@"" + path + @"AuthMode"));
            }
            catch
            {
                AuthMode = SmtpAuthMode.Password;
            }

            try
            {
                FallbackToPassword = bool.Parse(data.GetValue(@"" + path + @"FallbackToPassword"));
            }
            catch
            {
                FallbackToPassword = true;
            }

            try
            {
                AllowNtlm = bool.Parse(data.GetValue(@"" + path + @"AllowNtlm"));
            }
            catch
            {
                AllowNtlm = false;
            }

            try
            {
                Security = (SmtpSecurity)Enum.Parse(typeof(SmtpSecurity), data.GetValue(@"" + path + @"Security"));
            }
            catch
            {
                // profiles of earlier versions only know the Ssl flag
                bool ssl;
                try
                {
                    ssl = bool.Parse(data.GetValue(@"" + path + @"Ssl"));
                }
                catch
                {
                    ssl = false;
                }

                Security = !ssl ? SmtpSecurity.None : Port == 465 ? SmtpSecurity.ImplicitTls : SmtpSecurity.StartTls;
            }

            try
            {
                Subject = Data.UnescapeString(data.GetValue(@"" + path + @"Subject"));
            }
            catch
            {
                Subject = "";
            }

            try
            {
                UserName = Data.UnescapeString(data.GetValue(@"" + path + @"UserName"));
            }
            catch
            {
                UserName = "";
            }
        }

        public void StoreValues(Data data, string path)
        {
            data.SetValue(@"" + path + @"AddSignature", AddSignature.ToString());
            data.SetValue(@"" + path + @"Address", Data.EscapeString(Address));
            data.SetValue(@"" + path + @"Content", Data.EscapeString(Content));
            data.SetValue(@"" + path + @"Enabled", Enabled.ToString());
            data.SetValue(@"" + path + @"Password", _password);
            data.SetValue(@"" + path + @"Port", Port.ToString(CultureInfo.InvariantCulture));
            data.SetValue(@"" + path + @"Recipients", Data.EscapeString(Recipients));
            data.SetValue(@"" + path + @"SameTextAsClientMail", SameTextAsClientMail.ToString());
            data.SetValue(@"" + path + @"Server", Data.EscapeString(Server));
            data.SetValue(@"" + path + @"Security", Security.ToString());
            data.SetValue(@"" + path + @"AuthMode", AuthMode.ToString());
            data.SetValue(@"" + path + @"FallbackToPassword", FallbackToPassword.ToString());
            data.SetValue(@"" + path + @"AllowNtlm", AllowNtlm.ToString());
            // kept for profiles that are read by earlier versions
            data.SetValue(@"" + path + @"Ssl", Ssl.ToString());
            data.SetValue(@"" + path + @"Subject", Data.EscapeString(Subject));
            data.SetValue(@"" + path + @"UserName", Data.EscapeString(UserName));
        }

        public EmailSmtp Copy()
        {
            var copy = new EmailSmtp();

            copy.AddSignature = AddSignature;
            copy.Address = Address;
            copy.Content = Content;
            copy.Enabled = Enabled;
            copy.Password = Password;
            copy.Port = Port;
            copy.Recipients = Recipients;
            copy.SameTextAsClientMail = SameTextAsClientMail;
            copy.Server = Server;
            copy.Security = Security;
            copy.AuthMode = AuthMode;
            copy.FallbackToPassword = FallbackToPassword;
            copy.AllowNtlm = AllowNtlm;
            copy.Subject = Subject;
            copy.UserName = UserName;

            return copy;
        }

        public override bool Equals(object o)
        {
            if (!(o is EmailSmtp)) return false;
            var v = o as EmailSmtp;

            if (!AddSignature.Equals(v.AddSignature)) return false;
            if (!Address.Equals(v.Address)) return false;
            if (!Content.Equals(v.Content)) return false;
            if (!Enabled.Equals(v.Enabled)) return false;
            if (!Password.Equals(v.Password)) return false;
            if (!Port.Equals(v.Port)) return false;
            if (!Recipients.Equals(v.Recipients)) return false;
            if (!SameTextAsClientMail.Equals(v.SameTextAsClientMail)) return false;
            if (!Server.Equals(v.Server)) return false;
            if (!Security.Equals(v.Security)) return false;
            if (!AuthMode.Equals(v.AuthMode)) return false;
            if (!FallbackToPassword.Equals(v.FallbackToPassword)) return false;
            if (!AllowNtlm.Equals(v.AllowNtlm)) return false;
            if (!Subject.Equals(v.Subject)) return false;
            if (!UserName.Equals(v.UserName)) return false;

            return true;
        }

        public override string ToString()
        {
            var sb = new StringBuilder();

            sb.AppendLine("AddSignature=" + AddSignature);
            sb.AppendLine("Address=" + Address);
            sb.AppendLine("Content=" + Content);
            sb.AppendLine("Enabled=" + Enabled);
            sb.AppendLine("Password=" + Password);
            sb.AppendLine("Port=" + Port);
            sb.AppendLine("Recipients=" + Recipients);
            sb.AppendLine("SameTextAsClientMail=" + SameTextAsClientMail);
            sb.AppendLine("Server=" + Server);
            sb.AppendLine("Security=" + Security);
            sb.AppendLine("AuthMode=" + AuthMode);
            sb.AppendLine("FallbackToPassword=" + FallbackToPassword);
            sb.AppendLine("AllowNtlm=" + AllowNtlm);
            sb.AppendLine("Subject=" + Subject);
            sb.AppendLine("UserName=" + UserName);

            return sb.ToString();
        }

        public override int GetHashCode()
        {
            // ReSharper disable once BaseObjectGetHashCodeCallInGetHashCode
            return base.GetHashCode();
        }

        // Custom Code starts here
        // START_CUSTOM_SECTION:GENERAL
        // END_CUSTOM_SECTION:GENERAL
        // Custom Code ends here. Do not edit below
    }
}