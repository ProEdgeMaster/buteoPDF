using System;
using System.IO;
using System.Net.Security;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.RegularExpressions;
using clawSoft.clawPDF.Core.Jobs;
using clawSoft.clawPDF.Core.Policies;
using clawSoft.clawPDF.Core.Settings;
using clawSoft.clawPDF.Core.Settings.Enums;
using FluentFTP;
using FluentFTP.Exceptions;
using NLog;

namespace clawSoft.clawPDF.Core.Actions
{
    /// <summary>
    ///     Uploads the output files to an FTP server. The connection is protected with TLS (FTPS) by default:
    ///     the server certificate is validated, TLS 1.2 or later is required, the data channel is encrypted too,
    ///     and there is never a silent fall back to plain FTP.
    /// </summary>
    public class FtpAction : IAction, ICheckable
    {
        private const int ActionId = 18;
        private const int DefaultPort = 21;
        private const int ConnectTimeoutMs = 15000;
        private const int ReadTimeoutMs = 60000;

        private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

        private static readonly string InvalidPathCharRegex = string.Format(@"/\\|[{0}]+",
            Regex.Escape(new string(Path.GetInvalidPathChars()) + ":*?"));

        /// <summary>
        ///     Upload all output files with ftp
        /// </summary>
        /// <param name="job">The job to process</param>
        /// <returns>An ActionResult to determine the success and a list of errors</returns>
        public ActionResult ProcessJob(IJob job)
        {
            Logger.Debug("Launched ftp-Action");
            try
            {
                return FtpUpload(job);
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Exception while uploading a file to the ftp server");
                return new ActionResult(ActionId, 999);
            }
        }

        /// <summary>
        ///     Check if the profile is configured properly for this action
        /// </summary>
        /// <param name="profile">The profile to check</param>
        /// <returns>ActionResult with configuration problems</returns>
        public ActionResult Check(ConversionProfile profile)
        {
            var actionResult = new ActionResult();
            if (profile.Ftp.Enabled)
            {
                if (string.IsNullOrEmpty(profile.Ftp.Server))
                {
                    Logger.Error("No FTP server specified.");
                    actionResult.Add(ActionId, 100);
                }

                if (string.IsNullOrEmpty(profile.Ftp.UserName))
                {
                    Logger.Error("No FTP username specified.");
                    actionResult.Add(ActionId, 101);
                }

                if (profile.AutoSave.Enabled)
                    if (string.IsNullOrEmpty(profile.Ftp.Password))
                    {
                        Logger.Error("Automatic saving without ftp password.");
                        actionResult.Add(ActionId, 109);
                    }
            }

            return actionResult;
        }

        private ActionResult FtpUpload(IJob job)
        {
            // an organisation can forbid plain FTP: this is checked here again, whatever the profile says
            PolicyManager.Current.ApplyTo(job.Profile.Ftp);

            var actionResult = Check(job.Profile);
            if (!actionResult)
            {
                Logger.Error("Canceled FTP upload action.");
                return actionResult;
            }

            if (string.IsNullOrEmpty(job.Passwords.FtpPassword))
            {
                Logger.Error("No ftp password specified in action");
                return new ActionResult(ActionId, 102);
            }

            var ftpSettings = job.Profile.Ftp;
            if (!TryParseServer(ftpSettings.Server, out var host, out var port))
            {
                Logger.Error("The FTP server name is not valid.");
                return new ActionResult(ActionId, 100);
            }

            if (ftpSettings.Security == FtpSecurity.None)
                Logger.Warn("The FTP connection is NOT encrypted: the password and the documents are sent as plain text.");

            Logger.Debug("Creating ftp connection. Server: {0}, port: {1}, security: {2}, username: {3}", host,
                port == 0 ? DefaultPort : port, ftpSettings.Security, ftpSettings.UserName);

            using (var ftp = CreateClient(host, port, ftpSettings, job.Passwords.FtpPassword))
            {
                var certificateRejected = false;
                ftp.ValidateCertificate += (control, e) =>
                {
                    e.Accept = ShouldAcceptCertificate(e.PolicyErrors, e.Certificate, ftpSettings.CertificateThumbprint);
                    if (!e.Accept) certificateRejected = true;
                };

                try
                {
                    ftp.Connect();
                }
                catch (Exception ex)
                {
                    if (certificateRejected || ex is AuthenticationException || ex is FtpInvalidCertificateException)
                    {
                        Logger.Error(ex,
                            "The secure connection to the ftp server could not be established (certificate or TLS problem). There is no fallback to plain FTP.");
                        return new ActionResult(ActionId, 110);
                    }

                    if (IsConnectionProblem(ex))
                    {
                        Logger.Error(ex, "Can not connect to the ftp server");
                        return new ActionResult(ActionId, 108);
                    }

                    Logger.Error(ex, "Exception while login to ftp server");
                    return new ActionResult(ActionId, 104);
                }

                var fullDirectory = job.TokenReplacer.ReplaceTokens(ftpSettings.Directory).Trim();
                if (!IsValidPath(fullDirectory))
                {
                    Logger.Warn("Directory contains invalid characters \"" + fullDirectory + "\"");
                    fullDirectory = MakeValidPath(fullDirectory);
                }

                Logger.Debug("Directory on ftp server: " + fullDirectory);

                try
                {
                    foreach (var directory in SplitDirectories(fullDirectory))
                    {
                        if (!ftp.DirectoryExists(directory))
                        {
                            Logger.Debug("Create folder: " + directory);
                            ftp.CreateDirectory(directory);
                        }

                        Logger.Debug("Move to: " + directory);
                        ftp.SetWorkingDirectory(directory);
                    }
                }
                catch (Exception ex)
                {
                    Logger.Error(ex, "Exception while setting directory on ftp server");
                    return new ActionResult(ActionId, 105);
                }

                var addendum = "";
                if (ftpSettings.EnsureUniqueFilenames)
                {
                    Logger.Debug("Generate addendum for unique filename");
                    try
                    {
                        addendum = AddendumForUniqueFilename(Path.GetFileName(job.OutputFiles[0]), ftp);
                        Logger.Debug("The addendum for unique filename is \"" + addendum +
                                     "\" If empty, the file was already unique.");
                    }
                    catch (Exception ex)
                    {
                        Logger.Error(ex, "Exception while generating unique filename");
                        return new ActionResult(ActionId, 106);
                    }
                }

                foreach (var file in job.OutputFiles)
                    try
                    {
                        var targetFile = Path.GetFileNameWithoutExtension(file) + addendum + Path.GetExtension(file);
                        var status = ftp.UploadFile(file, MakeValidPath(targetFile),
                            ftpSettings.EnsureUniqueFilenames ? FtpRemoteExists.Skip : FtpRemoteExists.Overwrite);
                        if (status != FtpStatus.Success)
                        {
                            // Failed, or Skipped because a file with this name appeared in the meantime
                            Logger.Error("The upload of the file \"" + file + "\" did not succeed: " + status);
                            return new ActionResult(ActionId, 107);
                        }
                    }
                    catch (Exception ex)
                    {
                        Logger.Error(ex, "Exception while uploading the file \"" + file + "\"");
                        return new ActionResult(ActionId, 107);
                    }

                try
                {
                    ftp.Disconnect();
                }
                catch (Exception ex)
                {
                    Logger.Debug(ex, "The ftp connection did not close cleanly (the upload itself succeeded)");
                }
            }

            return new ActionResult();
        }

        /// <summary>
        ///     Creates the client for a profile. Never uses automatic detection of the encryption mode, so a server can
        ///     not make the client drop to plain FTP.
        /// </summary>
        internal static FtpClient CreateClient(string host, int port, Ftp settings, string password)
        {
            var client = new FtpClient(host, settings.UserName, password, port);

            var config = client.Config;
            config.ConnectTimeout = ConnectTimeoutMs;
            config.ReadTimeout = ReadTimeoutMs;
            config.DataConnectionConnectTimeout = ConnectTimeoutMs;
            config.DataConnectionReadTimeout = ReadTimeoutMs;
            config.RetryAttempts = 1;
            config.ValidateAnyCertificate = false;
            config.DataConnectionType = FtpDataConnectionType.AutoPassive;

            switch (settings.Security)
            {
                case FtpSecurity.ExplicitTls:
                    config.EncryptionMode = FtpEncryptionMode.Explicit;
                    break;
                case FtpSecurity.ImplicitTls:
                    config.EncryptionMode = FtpEncryptionMode.Implicit;
                    break;
                default:
                    config.EncryptionMode = FtpEncryptionMode.None;
                    break;
            }

            if (settings.Security != FtpSecurity.None)
            {
                // TLS 1.2 or later only; the data channel is encrypted as well, not just the login
                config.SslProtocols = SslProtocols.Tls12 | (SslProtocols)12288 /* Tls13 */;
                config.DataConnectionEncryption = true;
            }

            return client;
        }

        /// <summary>
        ///     Decides about the certificate of the server. A certificate that the system trusts is accepted; any other
        ///     one is only accepted if its thumbprint is the one entered in the profile (pinning).
        /// </summary>
        internal static bool ShouldAcceptCertificate(SslPolicyErrors errors, X509Certificate certificate,
            string pinnedThumbprint)
        {
            if (errors == SslPolicyErrors.None)
                return true;

            if (certificate != null && !string.IsNullOrWhiteSpace(pinnedThumbprint))
            {
                var pinned = NormalizeThumbprint(pinnedThumbprint);
                using (var cert = new X509Certificate2(certificate))
                using (var sha256 = SHA256.Create())
                {
                    var sha1Hash = NormalizeThumbprint(cert.Thumbprint);
                    var sha256Hash = BitConverter.ToString(sha256.ComputeHash(cert.RawData)).Replace("-", "");
                    if (pinned == sha1Hash || pinned == sha256Hash)
                    {
                        Logger.Info("The ftp server certificate is not trusted by the system ({0}), but matches the thumbprint in the profile.",
                            errors);
                        return true;
                    }
                }
            }

            Logger.Error("The ftp server certificate was rejected: {0}", errors);
            return false;
        }

        private static string NormalizeThumbprint(string thumbprint)
        {
            return Regex.Replace(thumbprint ?? "", @"[^0-9A-Fa-f]", "").ToUpperInvariant();
        }

        /// <summary>
        ///     Splits "host" or "host:port" (also "[::1]:990" and a leading "ftp://") into host and port. Port 0 means the
        ///     default port of the encryption mode.
        /// </summary>
        public static bool TryParseServer(string server, out string host, out int port)
        {
            host = null;
            port = 0;
            if (string.IsNullOrWhiteSpace(server)) return false;

            var value = server.Trim();
            if (value.StartsWith("ftp://", StringComparison.OrdinalIgnoreCase) ||
                value.StartsWith("ftps://", StringComparison.OrdinalIgnoreCase))
                value = value.Substring(value.IndexOf("://", StringComparison.Ordinal) + 3);
            value = value.TrimEnd('/');

            if (value.Length == 0 || value.IndexOfAny(new[] { '/', '\\', ' ', '@' }) >= 0) return false;

            string portText = null;
            if (value.StartsWith("["))
            {
                var end = value.IndexOf(']');
                if (end < 0) return false;
                host = value.Substring(1, end - 1);
                if (value.Length > end + 1)
                {
                    if (value[end + 1] != ':') return false;
                    portText = value.Substring(end + 2);
                }
            }
            else
            {
                var colon = value.LastIndexOf(':');
                if (colon >= 0 && value.IndexOf(':') == colon)
                {
                    host = value.Substring(0, colon);
                    portText = value.Substring(colon + 1);
                }
                else
                {
                    host = value;
                }
            }

            if (string.IsNullOrEmpty(host)) return false;
            if (portText != null && (!int.TryParse(portText, out port) || port < 1 || port > 65535)) return false;

            return true;
        }

        private static bool IsConnectionProblem(Exception ex)
        {
            for (var e = ex; e != null; e = e.InnerException)
                if (e is System.Net.Sockets.SocketException || e is TimeoutException)
                    return true;
            return false;
        }

        /// <summary>
        ///     Splits a directory path on the server; "." and ".." are dropped so a profile can not leave the
        ///     directory it points to.
        /// </summary>
        internal static string[] SplitDirectories(string fullDirectory)
        {
            var parts = fullDirectory.Split(new[] { "/" }, StringSplitOptions.RemoveEmptyEntries);
            var result = new System.Collections.Generic.List<string>();
            foreach (var part in parts)
            {
                var name = part.Trim();
                if (name.Length == 0 || name == "." || name == "..") continue;
                result.Add(name);
            }

            return result.ToArray();
        }

        private string AddendumForUniqueFilename(string fileName, FtpClient ftp)
        {
            var i = 1;
            var uniqueFileName = fileName;
            while (ftp.FileExists(uniqueFileName))
            {
                Logger.Debug("The file \"" + uniqueFileName + "\" already exist on ftp server directory");
                i++;
                uniqueFileName = fileName + "_" + i;
            }

            if (i > 1)
                return "_" + i;

            return "";
        }

        public static bool IsValidPath(string path)
        {
            if (path == null)
                throw new ArgumentNullException("path");

            return !Regex.IsMatch(path, InvalidPathCharRegex);
        }

        public static string MakeValidPath(string path)
        {
            if (path == null)
                throw new ArgumentNullException("path");

            return Regex.Replace(path, InvalidPathCharRegex, "_");
        }
    }
}
