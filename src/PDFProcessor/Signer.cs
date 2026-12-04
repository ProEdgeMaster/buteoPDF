using clawSoft.clawPDF.Core.Settings;
using clawSoft.clawPDF.Core.Settings.Enums;
using iText.Bouncycastleconnector;
using iText.Commons.Bouncycastle.Cert;
using iText.Forms.Form.Element;
using iText.Kernel.Colors;
using iText.Kernel.Exceptions;
using iText.Kernel.Font;
using iText.Kernel.Geom;
using iText.Kernel.Pdf;
using iText.Signatures;
using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace clawSoft.clawPDF.PDFProcessing
{
    internal class Signer
    {
        private readonly Logger _logger = LogManager.GetCurrentClassLogger();

        /// <summary>
        ///     Add a signature (set in profile) to a document, that is opened in the stamper.
        ///     The function does nothing, if signature settings are disabled.
        /// </summary>
        /// <param name="signer">Signer with document</param>
        /// <param name="profile">Profile with signature settings</param>
        /// <param name="jobPasswords">Passwords with PdfSignaturePassword</param>
        /// <param name="accounts">List of accounts</param>
        /// <exception cref="ProcessingException">In case of any error.</exception>
        public void SignPdfFile(PdfSigner signer, ConversionProfile profile, JobPasswords jobPasswords)
        {
            var signing = profile.PdfSettings.Signature;

            if (!profile.PdfSettings.Signature.Enabled) //Leave without signing
                return;

            _logger.Debug("Start signing file.");

            if (!File.Exists(signing.CertificateFile))
            {
                _logger.Error("Unable to find certification file: " + signing.CertificateFile);
                throw new ProcessingException("Canceled signing. Unable to find certification file.", 12200);
            }

            signing.CertificateFile = System.IO.Path.GetFullPath(signing.CertificateFile);

            if (string.IsNullOrEmpty(jobPasswords.PdfSignaturePassword))
            {
                _logger.Error("Launched signing without certification password.");
                throw new ProcessingException("Launched signing without certification password.", 12204);
            }
            if (IsValidCertificatePassword(signing.CertificateFile, jobPasswords.PdfSignaturePassword) == false)
            {
                _logger.Error("Canceled signing. The password for certificate '" + signing.CertificateFile + "' is wrong.");
                throw new ProcessingException("Canceled signing. The password for certificate '" + signing.CertificateFile + "' is wrong.", 12200);
            }
            if (CertificateHasPrivateKey(signing.CertificateFile, jobPasswords.PdfSignaturePassword) == false)
            {
                _logger.Error("Canceled signing. The certificate '" + signing.CertificateFile + "' has no private key.");
                throw new ProcessingException(
                    "Canceled signing. The certificate '" + signing.CertificateFile + "' has no private key.", 12201);
            }

            var timeServerAccount = signing.TimeServerUrl;
            if (timeServerAccount == null)
            {
                _logger.Error("Launched signing without available timeserver account.");
                throw new ProcessingException("Launched signing without available timeserver account.", 1);
            }

            try
            {
                DoSignPdfFile(signer, signing, jobPasswords);
            }
            catch (ProcessingException)
            {
                throw;
            }
            catch (PdfException ex) when (ex.InnerException is WebException)
            {
                throw new ProcessingException(ex.GetType() + " while signing:" + Environment.NewLine + ex.Message, 1);
            }
            catch (Exception ex)
            {
                throw new ProcessingException(ex.GetType() + " while signing:" + Environment.NewLine + ex.Message, 1);
            }
        }

        private static string BuildSignatureText(Signature signatureSettings, string signatureCommonName)
        {
            var text = signatureCommonName;
            text += "\n";
            if (!string.IsNullOrWhiteSpace(signatureSettings.SignLocation))
                text += signatureSettings.SignLocation + ", ";

            text += DateTime.Now.ToString("g");

            if (!string.IsNullOrWhiteSpace(signatureSettings.SignReason))
                text += "\n// " + signatureSettings.SignReason;

            return text;
        }

        private IOcspClient BuildOcspClient()
        {
            return new OcspClientBouncyCastle();
        }

        /// <summary>
        ///     Builds the signature appearance and the signer properties (iText 8/9 API: SignerProperties replaces
        ///     PdfSignatureAppearance) and applies them to the signer.
        /// </summary>
        private void BuildSignatureAppearance(PdfSigner signer, Signature signing, string signatureSubjectName)
        {
            var signatureText = BuildSignatureText(signing, signatureSubjectName);

            var fontPath = FontPathHelper.TryGetFontPath(FontPathHelper.DEFAULT_FONT_FILE);
            var font = PdfFontFactory.CreateFont(fontPath, PdfName.WinAnsiEncoding.GetValue());

            var appearance = new SignatureFieldAppearance(SignerProperties.IGNORED_ID);
            appearance.SetContent(signatureText);
            appearance.SetFont(font);
            appearance.SetFontColor(new DeviceRgb(0, 0, 0));

            //if (!signing.FitTextToSignatureSize)
            //    appearance.SetFontSize(signing.FontSize);

            var properties = new SignerProperties()
                .SetReason(signing.SignReason)
                .SetContact(signing.SignContact)
                .SetLocation(signing.SignLocation)
                .SetSignatureAppearance(appearance);

            if (!signing.AllowMultiSigning)
                properties.SetCertificationLevel(AccessPermissions.ANNOTATION_MODIFICATION);

            if (signing.DisplaySignatureInDocument)
            {
                var signPage = SignPageNr(signer, signing);
                var left = signing.LeftX;
                var bottom = signing.LeftY;
                var width = signing.RightX - left;
                var height = signing.RightY - bottom;

                properties.SetPageRect(new Rectangle(left, bottom, width, height));
                properties.SetPageNumber(signPage);
            }

            signer.SetSignerProperties(properties);
        }

        private ITSAClient BuildTimeServerClient(Signature signing, JobPasswords jobPasswords)
        {
            if (string.IsNullOrWhiteSpace(signing.TimeServerUrl))
                return null;

            // a login that was typed during the job wins over the (possibly empty) one of the profile
            var loginName = string.IsNullOrEmpty(jobPasswords?.PdfTimeServerLoginName)
                ? signing.TimeServerLoginName
                : jobPasswords.PdfTimeServerLoginName;
            var password = string.IsNullOrEmpty(jobPasswords?.PdfTimeServerPassword)
                ? signing.TimeServerPassword
                : jobPasswords.PdfTimeServerPassword;

            return signing.TimeServerIsSecured
                ? new TSAClientBouncyCastle(signing.TimeServerUrl, loginName, password, 8192, "SHA-256")
                : new TSAClientBouncyCastle(signing.TimeServerUrl, "", "", 8192, "SHA-256");
        }

        private bool CertificateHasPrivateKey(string certificateFilename, string certificatePassword)
        {
            using (var cert = new X509Certificate2(certificateFilename, certificatePassword))
            {
                return cert.HasPrivateKey;
            }
        }

        private void DoSignPdfFile(PdfSigner signer, Signature signing, JobPasswords jobPasswords)
        {
            // The certificate is read with the .NET X509Certificate2; the private key never leaves the .NET crypto provider.
            using (var certificate = new X509Certificate2(signing.CertificateFile, jobPasswords.PdfSignaturePassword))
            {
                var chain = BuildCertificateChain(certificate, signing.CertificateFile, jobPasswords.PdfSignaturePassword);
                var pks = new DotNetExternalSignature(certificate, DIGEST_ALGORITHM);
                var ocspClient = BuildOcspClient();
                var tsaClient = BuildTimeServerClient(signing, jobPasswords);

                // Common name of the certificate (falls back to the whole subject if it has none)
                var signatureSubjectName = certificate.GetNameInfo(X509NameType.SimpleName, false);
                if (string.IsNullOrWhiteSpace(signatureSubjectName))
                    signatureSubjectName = certificate.Subject.Replace("CN=", "");

                BuildSignatureAppearance(signer, signing, signatureSubjectName);

                var cryptoStandard = PdfSigner.CryptoStandard.CADES;
                signer.SignDetached(pks, chain, null, ocspClient, tsaClient, 0, cryptoStandard);
            }
        }

        private const string DIGEST_ALGORITHM = "SHA-512";

        /// <summary>
        ///     Chain of the signing certificate (leaf first): the certificates stored in the PKCS#12 file are used to
        ///     complete it, without any revocation check (that is done by the OCSP / time server clients).
        /// </summary>
        private static IX509Certificate[] BuildCertificateChain(X509Certificate2 certificate, string file, string password)
        {
            var factory = BouncyCastleFactoryCreator.GetFactory();

            var extra = new X509Certificate2Collection();
            extra.Import(file, password, X509KeyStorageFlags.DefaultKeySet);

            var chain = new X509Chain();
            chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
            chain.ChainPolicy.VerificationFlags = X509VerificationFlags.AllowUnknownCertificateAuthority;
            chain.ChainPolicy.ExtraStore.AddRange(extra);
            chain.Build(certificate);

            var result = new List<IX509Certificate>();
            foreach (var element in chain.ChainElements)
                using (var stream = new MemoryStream(element.Certificate.RawData))
                    result.Add(factory.CreateX509Certificate(stream));

            if (result.Count == 0)
                using (var stream = new MemoryStream(certificate.RawData))
                    result.Add(factory.CreateX509Certificate(stream));

            return result.ToArray();
        }

        private bool IsValidCertificatePassword(string certificateFilename, string certificatePassword)
        {
            try
            {
                using (new X509Certificate2(certificateFilename, certificatePassword))
                {
                    return true;
                }
            }
            catch (CryptographicException)
            {
                return false;
            }
        }

        private int SignPageNr(PdfSigner signer, Signature signing)
        {
            switch (signing.SignaturePage)
            {
                case SignaturePage.CustomPage:
                    if (signing.SignatureCustomPage > signer.GetDocument().GetNumberOfPages())
                        return signer.GetDocument().GetNumberOfPages();
                    if (signing.SignatureCustomPage < 1)
                        return 1;
                    return signing.SignatureCustomPage;

                case SignaturePage.LastPage:
                    return signer.GetDocument().GetNumberOfPages();

                default:
                    return 1;
            }
        }
    }
}