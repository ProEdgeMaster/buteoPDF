using System;
using System.ServiceProcess;
using System.Threading;

namespace ButeoPDF.Utilities
{
    /// <summary>
    ///     Waits for the Windows print spooler service.
    /// </summary>
    public static class PrintSpoolerHelper
    {
        /// <summary>
        ///     Blocks until the spooler runs or the timeout has elapsed.
        ///     Do not call it on a UI thread without a good reason: it polls every half second.
        /// </summary>
        /// <returns>true if the spooler is running</returns>
        public static bool WaitUntilRunning(int timeoutMs = 120000)
        {
            try
            {
                using (var spooler = new ServiceController("Spooler"))
                {
                    var end = Environment.TickCount + timeoutMs;
                    while (true)
                    {
                        spooler.Refresh();
                        if (spooler.Status == ServiceControllerStatus.Running)
                            return true;

                        if (unchecked(Environment.TickCount - end) >= 0)
                            return false;

                        Thread.Sleep(500);
                    }
                }
            }
            catch (InvalidOperationException)
            {
                // the service does not exist or cannot be queried
                return false;
            }
        }
    }
}
