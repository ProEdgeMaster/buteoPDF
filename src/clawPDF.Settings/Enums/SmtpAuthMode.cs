namespace clawSoft.clawPDF.Core.Settings.Enums
{
    /// <summary>
    ///     How ButeoPDF authenticates at the SMTP server.
    /// </summary>
    public enum SmtpAuthMode
    {
        /// <summary>User name and password (the behaviour of earlier versions).</summary>
        Password,

        /// <summary>
        ///     Integrated Windows authentication with the account of the signed-in user (Kerberos, optionally NTLM),
        ///     for example against an on-premises Exchange server. No password is needed.
        /// </summary>
        Integrated,

        /// <summary>No authentication (relay that trusts the address of the computer).</summary>
        Anonymous
    }
}
