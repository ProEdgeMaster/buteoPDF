using System;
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
    ///     Upload the converted documents with FTP
    /// </summary>
    public class Ftp
    {
        /// <summary>
        ///     Password that is used to authenticate at the server
        /// </summary>
        private string _password;

        public Ftp()
        {
            Init();
        }

        /// <summary>
        ///     Target directory on the server
        /// </summary>
        public string Directory { get; set; }

        /// <summary>
        ///     If true, this action will be executed
        /// </summary>
        public bool Enabled { get; set; }

        /// <summary>
        ///     If true, files with the same name will not be overwritten on the server. A counter will be appended instead (i.e.
        ///     document_2.pdf)
        /// </summary>
        public bool EnsureUniqueFilenames { get; set; }

        /// <summary>
        ///     Optional SHA-1/SHA-256 thumbprint of the server certificate. Only a certificate with this thumbprint is
        ///     accepted when the normal validation fails (for servers with an internal or self-signed certificate).
        /// </summary>
        public string CertificateThumbprint { get; set; }

        /// <summary>
        ///     How the connection is protected (explicit TLS, implicit TLS or plain FTP)
        /// </summary>
        public FtpSecurity Security { get; set; }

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
        ///     Hostname or IP address of the FTP server
        /// </summary>
        public string Server { get; set; }

        /// <summary>
        ///     User name that is used to authenticate at the server
        /// </summary>
        public string UserName { get; set; }

        private void Init()
        {
            CertificateThumbprint = "";
            Directory = "";
            Enabled = false;
            EnsureUniqueFilenames = false;
            Security = FtpSecurity.ExplicitTls;
            Password = "";
            Server = "";
            UserName = "";
        }

        public void ReadValues(Data data, string path)
        {
            try
            {
                Directory = Data.UnescapeString(data.GetValue(@"" + path + @"Directory"));
            }
            catch
            {
                Directory = "";
            }

            try
            {
                Enabled = bool.Parse(data.GetValue(@"" + path + @"Enabled"));
            }
            catch
            {
                Enabled = false;
            }

            try
            {
                EnsureUniqueFilenames = bool.Parse(data.GetValue(@"" + path + @"EnsureUniqueFilenames"));
            }
            catch
            {
                EnsureUniqueFilenames = false;
            }

            try
            {
                CertificateThumbprint = Data.UnescapeString(data.GetValue(@"" + path + @"CertificateThumbprint"));
            }
            catch
            {
                CertificateThumbprint = "";
            }

            try
            {
                Security = (FtpSecurity)Enum.Parse(typeof(FtpSecurity), data.GetValue(@"" + path + @"Security"));
            }
            catch
            {
                // profiles saved before FTPS support were plain FTP; they keep working until the policy forbids it
                Security = FtpSecurity.None;
            }

            _password = data.GetValue(@"" + path + @"Password");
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
                UserName = Data.UnescapeString(data.GetValue(@"" + path + @"UserName"));
            }
            catch
            {
                UserName = "";
            }
        }

        public void StoreValues(Data data, string path)
        {
            data.SetValue(@"" + path + @"Directory", Data.EscapeString(Directory));
            data.SetValue(@"" + path + @"Enabled", Enabled.ToString());
            data.SetValue(@"" + path + @"EnsureUniqueFilenames", EnsureUniqueFilenames.ToString());
            data.SetValue(@"" + path + @"CertificateThumbprint", Data.EscapeString(CertificateThumbprint));
            data.SetValue(@"" + path + @"Security", Security.ToString());
            data.SetValue(@"" + path + @"Password", _password);
            data.SetValue(@"" + path + @"Server", Data.EscapeString(Server));
            data.SetValue(@"" + path + @"UserName", Data.EscapeString(UserName));
        }

        public Ftp Copy()
        {
            var copy = new Ftp();

            copy.Directory = Directory;
            copy.Enabled = Enabled;
            copy.EnsureUniqueFilenames = EnsureUniqueFilenames;
            copy.CertificateThumbprint = CertificateThumbprint;
            copy.Security = Security;
            copy.Password = Password;
            copy.Server = Server;
            copy.UserName = UserName;

            return copy;
        }

        public override bool Equals(object o)
        {
            if (!(o is Ftp)) return false;
            var v = o as Ftp;

            if (!Directory.Equals(v.Directory)) return false;
            if (!Enabled.Equals(v.Enabled)) return false;
            if (!EnsureUniqueFilenames.Equals(v.EnsureUniqueFilenames)) return false;
            if (!CertificateThumbprint.Equals(v.CertificateThumbprint)) return false;
            if (!Security.Equals(v.Security)) return false;
            if (!Password.Equals(v.Password)) return false;
            if (!Server.Equals(v.Server)) return false;
            if (!UserName.Equals(v.UserName)) return false;

            return true;
        }

        public override string ToString()
        {
            var sb = new StringBuilder();

            sb.AppendLine("Directory=" + Directory);
            sb.AppendLine("Enabled=" + Enabled);
            sb.AppendLine("EnsureUniqueFilenames=" + EnsureUniqueFilenames);
            sb.AppendLine("CertificateThumbprint=" + CertificateThumbprint);
            sb.AppendLine("Security=" + Security);
            sb.AppendLine("Password=" + (string.IsNullOrEmpty(Password) ? "" : "********"));
            sb.AppendLine("Server=" + Server);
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