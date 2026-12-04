using clawSoft.clawPDF.Core.Settings;

namespace clawSoft.clawPDF.Core.Helper
{
    /// <summary>
    ///     Removes every secret from a settings object. Used when settings are exported to a file that is copied to other
    ///     computers: the file must never carry passwords, not even protected ones.
    ///     Names, servers, user names and file paths are not secrets and stay.
    /// </summary>
    public static class SecretsRemover
    {
        /// <summary>Empties all passwords and secrets of the given settings (the object itself is changed).</summary>
        public static void RemoveSecrets(clawPDFSettings settings)
        {
            if (settings == null) return;

            foreach (var profile in settings.ConversionProfiles) RemoveSecrets(profile);

            foreach (var api in settings.ApplicationSettings.ApiAccess)
                api.ApiSecret = "";
        }

        /// <summary>Empties all passwords of one profile.</summary>
        public static void RemoveSecrets(ConversionProfile profile)
        {
            profile.Ftp.Password = "";
            profile.EmailSmtp.Password = "";
            profile.PdfSettings.Security.OwnerPassword = "";
            profile.PdfSettings.Security.UserPassword = "";
            profile.PdfSettings.Signature.SignaturePassword = "";
            profile.PdfSettings.Signature.TimeServerPassword = "";
        }
    }
}
