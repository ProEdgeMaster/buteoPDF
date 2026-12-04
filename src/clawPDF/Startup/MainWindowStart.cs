using clawSoft.clawPDF.Threading;
using NLog;

namespace clawSoft.clawPDF.Startup
{
    internal class MainWindowStart : MaybePipedStart
    {
        private readonly Logger _logger = LogManager.GetCurrentClassLogger();

        internal override string ComposePipeMessage()
        {
            return "ShowMain|";
        }

        internal override bool StartApplication()
        {
            // No other instance is running, so this one becomes the resident one, exactly like /Background:
            // it keeps the pipe server and the tray icon, and closing the window with X only closes the window.
            // (Without this, a window opened with the mouse ended the whole application when it was closed.)
            _logger.Debug("Starting the tray icon so the application stays resident");
            new BackgroundStart().StartApplication();

            _logger.Debug("Starting main form");
            ThreadManager.Instance.StartMainWindowThread();

            return true;
        }
    }
}