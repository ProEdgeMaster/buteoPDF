using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using NLog;

namespace ButeoPDF.Shared.Helper
{
    /// <summary>
    ///     Opens a web address or a mail link with the default application.
    /// </summary>
    public static class UrlLauncher
    {
        private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

        public static void Open(string url)
        {
            if (string.IsNullOrWhiteSpace(url))
                return;

            try
            {
                using (Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }))
                {
                }
            }
            catch (Exception ex) when (ex is Win32Exception || ex is FileNotFoundException)
            {
                Logger.Warn(ex, "The address could not be opened: " + url);
            }
        }
    }
}
