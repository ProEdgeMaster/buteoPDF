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

        // Output and compliance
        public const string OutputFolder = "OutputFolder";
        public const string OutputFormat = "OutputFormat";
        public const string OcrLanguage = "OcrLanguage";
        public const string DisableOpenViewer = "DisableOpenViewer";

        public static readonly string[] All =
        {
            Language, Theme, LoggingLevel, AskSwitchDefaultPrinter, PrinterDialogTopMost,
            DisableScripting, DisableCustomGhostscriptParameters, DisableFtp, DisableSmtp, DisableEmailClient,
            LockProfileManagement, RequireSecureFtp, DisableCredentialManager, OutputFolder, OutputFormat, OcrLanguage, DisableOpenViewer
        };
    }
}
