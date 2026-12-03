using iText.Commons.Bouncycastle.Cert;
using iText.Signatures;
using System;
using System.IO;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace clawSoft.clawPDF.PDFProcessing
{
    /// <summary>
    ///     iText external signature that signs with the private key of a .NET X509Certificate2 (RSA or ECDSA), so no
    ///     BouncyCastle key conversion is needed. iText hashes nothing here: it passes the data to sign and expects the
    ///     signature (RSA PKCS#1 v1.5, or a DER encoded ECDSA signature).
    /// </summary>
    internal class DotNetExternalSignature : IExternalSignature
    {
        private readonly string _digestAlgorithm;
        private readonly HashAlgorithmName _hashAlgorithmName;
        private readonly RSA _rsa;
        private readonly ECDsa _ecdsa;

        public DotNetExternalSignature(X509Certificate2 certificate, string digestAlgorithm)
        {
            _digestAlgorithm = digestAlgorithm;
            _hashAlgorithmName = ToHashAlgorithmName(digestAlgorithm);

            _rsa = certificate.GetRSAPrivateKey();
            if (_rsa == null)
                _ecdsa = certificate.GetECDsaPrivateKey();

            if (_rsa == null && _ecdsa == null)
                throw new CryptographicException("The certificate has no RSA or ECDSA private key that can be used for signing.");
        }

        public string GetDigestAlgorithmName()
        {
            return _digestAlgorithm;
        }

        public string GetSignatureAlgorithmName()
        {
            return _rsa != null ? "RSA" : "ECDSA";
        }

        public ISignatureMechanismParams GetSignatureMechanismParameters()
        {
            return null;
        }

        public byte[] Sign(byte[] message)
        {
            if (_rsa != null)
                return _rsa.SignData(message, _hashAlgorithmName, RSASignaturePadding.Pkcs1);

            // .NET returns the IEEE P1363 form (r || s); PDF signatures need a DER encoded ECDSA signature.
            return P1363ToDer(_ecdsa.SignData(message, _hashAlgorithmName));
        }

        private static HashAlgorithmName ToHashAlgorithmName(string digestAlgorithm)
        {
            switch (digestAlgorithm.Replace("-", "").ToUpperInvariant())
            {
                case "SHA256": return HashAlgorithmName.SHA256;
                case "SHA384": return HashAlgorithmName.SHA384;
                case "SHA512": return HashAlgorithmName.SHA512;
                case "SHA1": return HashAlgorithmName.SHA1;
                default: throw new NotSupportedException("Digest algorithm not supported: " + digestAlgorithm);
            }
        }

        private static byte[] P1363ToDer(byte[] signature)
        {
            var half = signature.Length / 2;
            var r = EncodeInteger(signature, 0, half);
            var s = EncodeInteger(signature, half, half);

            using (var stream = new MemoryStream())
            {
                stream.WriteByte(0x30);
                WriteLength(stream, r.Length + s.Length);
                stream.Write(r, 0, r.Length);
                stream.Write(s, 0, s.Length);
                return stream.ToArray();
            }
        }

        private static byte[] EncodeInteger(byte[] data, int offset, int count)
        {
            // strip leading zeros, then add one back if the high bit is set (DER integers are signed)
            var start = offset;
            var end = offset + count;
            while (start < end - 1 && data[start] == 0)
                start++;

            var length = end - start;
            var needsPadding = (data[start] & 0x80) != 0;

            using (var stream = new MemoryStream())
            {
                stream.WriteByte(0x02);
                WriteLength(stream, length + (needsPadding ? 1 : 0));
                if (needsPadding)
                    stream.WriteByte(0);
                stream.Write(data, start, length);
                return stream.ToArray();
            }
        }

        private static void WriteLength(Stream stream, int length)
        {
            if (length < 0x80)
            {
                stream.WriteByte((byte)length);
            }
            else if (length <= 0xFF)
            {
                stream.WriteByte(0x81);
                stream.WriteByte((byte)length);
            }
            else
            {
                stream.WriteByte(0x82);
                stream.WriteByte((byte)(length >> 8));
                stream.WriteByte((byte)length);
            }
        }
    }
}
