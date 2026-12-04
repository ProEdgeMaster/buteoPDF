namespace clawSoft.clawPDF.Core.Settings.Enums
{
    /// <summary>
    ///     How the connection to the SMTP server is protected.
    /// </summary>
    public enum SmtpSecurity
    {
        /// <summary>Not encrypted (typically port 25 on an internal relay). Legacy only.</summary>
        None,

        /// <summary>The connection starts in clear text and is upgraded with STARTTLS (typically port 587).</summary>
        StartTls,

        /// <summary>TLS from the first byte (SMTPS, typically port 465).</summary>
        ImplicitTls
    }
}
