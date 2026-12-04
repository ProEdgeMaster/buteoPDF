using clawSoft.clawPDF.Core.Policies;
using clawSoft.clawPDF.Core.Settings;
using NLog;

namespace clawSoft.clawPDF.Core.Helper
{
    /// <summary>Which secret of a profile is meant. The name is part of the Credential Manager target.</summary>
    public enum SecretKind
    {
        Ftp,
        Smtp,
        PdfOwner,
        PdfUser,
        Certificate,
        TimeServer
    }

    /// <summary>
    ///     Finds passwords that are not saved in the profile in the Windows Credential Manager of the current user, so
    ///     profiles with automatic saving work on computers that got the settings without any password.
    ///     A password saved in the profile always wins. The target names are:
    ///     ButeoPDF/&lt;Kind&gt;/&lt;profile name&gt; (only this profile) and ButeoPDF/&lt;Kind&gt; (every profile),
    ///     with Kind = FTP, SMTP, PdfOwner, PdfUser, Certificate or TimeServer.
    ///     Passwords are never taken from Group Policy: policy values can be read by every user of the domain.
    /// </summary>
    public static class SecretResolver
    {
        public const string TargetPrefix = "ButeoPDF";

        private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

        /// <summary>Where the secrets are looked up (replaced in tests).</summary>
        public static ICredentialStore Store { get; set; } = new WindowsCredentialStore();

        /// <summary>The policy "Do not use the Windows Credential Manager" switches the lookup off.</summary>
        private static bool Enabled => !PolicyManager.Current.IsFeatureDisabled(PolicyNames.DisableCredentialManager);

        private static string KindName(SecretKind kind)
        {
            switch (kind)
            {
                case SecretKind.Ftp: return "FTP";
                case SecretKind.Smtp: return "SMTP";
                default: return kind.ToString();
            }
        }

        /// <summary>The targets that are tried, in this order.</summary>
        public static string[] Targets(SecretKind kind, string profileName)
        {
            var prefix = TargetPrefix + "/" + KindName(kind);
            return string.IsNullOrWhiteSpace(profileName)
                ? new[] { prefix }
                : new[] { prefix + "/" + profileName, prefix };
        }

        /// <summary>Reads the secret from the credential store, if the feature is not switched off by policy.</summary>
        public static bool TryResolve(SecretKind kind, string profileName, out string userName, out string password)
        {
            userName = null;
            password = null;
            if (!Enabled) return false;

            foreach (var target in Targets(kind, profileName))
            {
                string user, secret;
                bool found;
                try
                {
                    found = Store.TryRead(target, out user, out secret);
                }
                catch (System.Exception ex)
                {
                    Logger.Warn(ex, "The credential '{0}' could not be read", target);
                    continue;
                }

                if (found && !string.IsNullOrEmpty(secret))
                {
                    Logger.Debug("The {0} password of profile '{1}' comes from the Windows Credential Manager (target {2})",
                        KindName(kind), profileName, target);
                    userName = user;
                    password = secret;
                    return true;
                }
            }

            return false;
        }

        /// <summary>True if the password is saved in the profile or can be found in the credential store.</summary>
        public static bool HasSecret(SecretKind kind, string profileName, string savedPassword)
        {
            string user, password;
            return !string.IsNullOrEmpty(savedPassword) || TryResolve(kind, profileName, out user, out password);
        }

        /// <summary>
        ///     Fills the passwords that the profile does not have from the credential store. The profile of a job is a
        ///     copy of the stored one, so these passwords are used for the job only and never written to the settings.
        /// </summary>
        public static void ApplyTo(ConversionProfile profile)
        {
            if (profile == null || !Enabled) return;

            var name = profile.Name;
            string user, password;

            if (profile.Ftp.Enabled && string.IsNullOrEmpty(profile.Ftp.Password) &&
                TryResolve(SecretKind.Ftp, name, out user, out password))
                profile.Ftp.Password = password;

            if (profile.EmailSmtp.Enabled && string.IsNullOrEmpty(profile.EmailSmtp.Password) &&
                TryResolve(SecretKind.Smtp, name, out user, out password))
                profile.EmailSmtp.Password = password;

            var security = profile.PdfSettings.Security;
            if (security.Enabled)
            {
                if (string.IsNullOrEmpty(security.OwnerPassword) &&
                    TryResolve(SecretKind.PdfOwner, name, out user, out password))
                    security.OwnerPassword = password;

                if (security.RequireUserPassword && string.IsNullOrEmpty(security.UserPassword) &&
                    TryResolve(SecretKind.PdfUser, name, out user, out password))
                    security.UserPassword = password;
            }

            var signature = profile.PdfSettings.Signature;
            if (signature.Enabled)
            {
                if (string.IsNullOrEmpty(signature.SignaturePassword) &&
                    TryResolve(SecretKind.Certificate, name, out user, out password))
                    signature.SignaturePassword = password;

                if (signature.TimeServerIsSecured && string.IsNullOrEmpty(signature.TimeServerPassword) &&
                    TryResolve(SecretKind.TimeServer, name, out user, out password))
                {
                    signature.TimeServerPassword = password;
                    // the user name of the credential is the login of the time server, if the profile has none
                    if (string.IsNullOrEmpty(signature.TimeServerLoginName) && !string.IsNullOrEmpty(user))
                        signature.TimeServerLoginName = user;
                }
            }
        }
    }
}
