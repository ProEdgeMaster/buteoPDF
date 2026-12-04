using System.Collections.Generic;
using System.IO;
using clawSoft.clawPDF.Core.Settings;

namespace clawSoft.clawPDF.Core.Helper
{
    /// <summary>What is wrong with a profile after settings were imported from a file without passwords.</summary>
    public enum ImportIssueKind
    {
        /// <summary>Automatic saving needs a password that is not saved: the job can not ask for it and will fail.</summary>
        AutoSavePasswordMissing,

        /// <summary>The certificate file of the digital signature does not exist on this computer.</summary>
        CertificateFileMissing
    }

    public class ImportIssue
    {
        public ImportIssue(string profileName, ImportIssueKind kind, string detail)
        {
            ProfileName = profileName;
            Kind = kind;
            Detail = detail;
        }

        public string ProfileName { get; }
        public ImportIssueKind Kind { get; }

        /// <summary>The password or file that is involved, as a short English label (FTP, SMTP, ...) or the file path.</summary>
        public string Detail { get; }
    }

    /// <summary>
    ///     Finds the profiles that will not work after an import. Exported files have no passwords: when a job is started
    ///     by a person the application asks for them, but profiles with automatic saving can not ask unless the password
    ///     is in the Windows Credential Manager (SecretResolver).
    /// </summary>
    public static class ImportReviewer
    {
        public static IList<ImportIssue> Review(clawPDFSettings settings, System.Func<string, bool> fileExists = null)
        {
            if (fileExists == null) fileExists = File.Exists;
            var issues = new List<ImportIssue>();

            foreach (var profile in settings.ConversionProfiles)
            {
                if (profile.AutoSave.Enabled)
                {
                    if (profile.Ftp.Enabled && !SecretResolver.HasSecret(SecretKind.Ftp, profile.Name, profile.Ftp.Password))
                        issues.Add(new ImportIssue(profile.Name, ImportIssueKind.AutoSavePasswordMissing, "FTP"));

                    if (profile.EmailSmtp.Enabled && !SecretResolver.HasSecret(SecretKind.Smtp, profile.Name, profile.EmailSmtp.Password))
                        issues.Add(new ImportIssue(profile.Name, ImportIssueKind.AutoSavePasswordMissing, "SMTP"));

                    var security = profile.PdfSettings.Security;
                    if (security.Enabled && !SecretResolver.HasSecret(SecretKind.PdfOwner, profile.Name, security.OwnerPassword))
                        issues.Add(new ImportIssue(profile.Name, ImportIssueKind.AutoSavePasswordMissing, "PDF owner"));
                    if (security.Enabled && security.RequireUserPassword && !SecretResolver.HasSecret(SecretKind.PdfUser, profile.Name, security.UserPassword))
                        issues.Add(new ImportIssue(profile.Name, ImportIssueKind.AutoSavePasswordMissing, "PDF user"));
                }

                var signature = profile.PdfSettings.Signature;
                if (signature.Enabled)
                {
                    if (profile.AutoSave.Enabled && !SecretResolver.HasSecret(SecretKind.Certificate, profile.Name, signature.SignaturePassword))
                        issues.Add(new ImportIssue(profile.Name, ImportIssueKind.AutoSavePasswordMissing, "certificate"));

                    if (profile.AutoSave.Enabled && signature.TimeServerIsSecured &&
                        !SecretResolver.HasSecret(SecretKind.TimeServer, profile.Name, signature.TimeServerPassword))
                        issues.Add(new ImportIssue(profile.Name, ImportIssueKind.AutoSavePasswordMissing, "time server"));

                    if (!string.IsNullOrEmpty(signature.CertificateFile) && !fileExists(signature.CertificateFile))
                        issues.Add(new ImportIssue(profile.Name, ImportIssueKind.CertificateFileMissing,
                            signature.CertificateFile));
                }
            }

            return issues;
        }
    }
}
