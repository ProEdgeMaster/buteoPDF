namespace clawSoft.clawPDF.Core.Settings.Enums
{
    /// <summary>
    ///     How the connection to the FTP server is protected.
    /// </summary>
    public enum FtpSecurity
    {
        /// <summary>FTPS with explicit TLS (AUTH TLS on port 21). Recommended.</summary>
        ExplicitTls,

        /// <summary>FTPS with implicit TLS (TLS from the first byte, usually port 990).</summary>
        ImplicitTls,

        /// <summary>Plain FTP: user name, password and documents travel unencrypted. Legacy only.</summary>
        None
    }
}
