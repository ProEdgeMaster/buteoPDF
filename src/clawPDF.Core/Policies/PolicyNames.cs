namespace clawSoft.clawPDF.Core.Policies
{
    /// <summary>Registry value names of the ButeoPDF Group Policy templates (ButeoPDF.admx).</summary>
    public static class PolicyNames
    {
        // Application
        public const string Language = "Language";
        public const string Theme = "Theme";
        public const string LoggingLevel = "LoggingLevel";
        public const string AskSwitchDefaultPrinter = "AskSwitchDefaultPrinter";
        public const string PrinterDialogTopMost = "PrinterDialogTopMost";

        // Security restrictions
        public const string DisableScripting = "DisableScripting";
        public const string DisableCustomGhostscriptParameters = "DisableCustomGhostscriptParameters";
        public const string DisableFtp = "DisableFtp";
        public const string DisableSmtp = "DisableSmtp";
        public const string DisableEmailClient = "DisableEmailClient";
        public const string LockProfileManagement = "LockProfileManagement";
        public const string RequireSecureFtp = "RequireSecureFtp";
        public const string DisableCredentialManager = "DisableCredentialManager";
        public const string RequireSecureSmtp = "RequireSecureSmtp";

        // E-mail (SMTP) settings: defaults for profiles that are not configured yet, or enforced if SmtpEnforce is set
        public const string SmtpServer = "SmtpServer";
        public const string SmtpPort = "SmtpPort";
        public const string SmtpSecurity = "SmtpSecurity";
        public const string SmtpAuthMode = "SmtpAuthMode";
        public const string SmtpSender = "SmtpSender";
        public const string SmtpAllowNtlm = "SmtpAllowNtlm";
        public const string SmtpFallbackToPassword = "SmtpFallbackToPassword";
        public const string SmtpEnforce = "SmtpEnforce";

        // Outlook action: warning limit for the size of the attachments in MB (0 = no warning), replaces the profile value
        public const string OutlookAttachmentWarningMb = "OutlookAttachmentWarningMb";

        // Output and compliance
        public const string OutputFolder = "OutputFolder";
        public const string OutputFormat = "OutputFormat";
        public const string OcrLanguage = "OcrLanguage";
        public const string DisableOpenViewer = "DisableOpenViewer";

        public static readonly string[] All =
        {
            Language, Theme, LoggingLevel, AskSwitchDefaultPrinter, PrinterDialogTopMost,
            DisableScripting, DisableCustomGhostscriptParameters, DisableFtp, DisableSmtp, DisableEmailClient,
            LockProfileManagement, RequireSecureFtp, DisableCredentialManager, RequireSecureSmtp,
            SmtpServer, SmtpPort, SmtpSecurity, SmtpAuthMode, SmtpSender, SmtpAllowNtlm, SmtpFallbackToPassword,
            SmtpEnforce, OutlookAttachmentWarningMb, OutputFolder, OutputFormat, OcrLanguage, DisableOpenViewer
        };
    }
}
