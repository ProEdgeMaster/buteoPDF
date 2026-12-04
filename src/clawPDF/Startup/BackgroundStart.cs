using System;
using System.Drawing;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using clawSoft.clawPDF.Shared.Helper;
using clawSoft.clawPDF.Threading;
using clawSoft.clawPDF.Utilities.Threading;
using Microsoft.Win32;
using NLog;

namespace clawSoft.clawPDF.Startup
{
    /// <summary>
    ///     Keeps ButeoPDF resident in the user's session (System Tray) so the Named Pipe server
    ///     remains active and print jobs open immediately without cold-starting the CLR.
    /// </summary>
    internal class BackgroundStart : MaybePipedStart
    {
        private readonly Logger _logger = LogManager.GetCurrentClassLogger();

        internal override string ComposePipeMessage()
        {
            // Another instance is already running in this session; no-op.
            return "";
        }

        internal override bool StartApplication()
        {
            _logger.Debug("Starting background tray thread");
            ThreadManager.Instance.IsBackgroundMode = true;

            var trayThread = new SynchronizedThread(RunTrayLoop)
            {
                Name = "BackgroundTrayThread"
            };
            trayThread.SetApartmentState(ApartmentState.STA);
            ThreadManager.Instance.StartSynchronizedThread(trayThread);

            return true;
        }

        private void RunTrayLoop()
        {
            try
            {
                var translator = TranslationHelper.Instance.TranslatorInstance;
                var openText = translator.GetTranslation("BackgroundTray", "OpenMenuItem", "Open ButeoPDF");
                var exitText = translator.GetTranslation("BackgroundTray", "ExitMenuItem", "Exit");

                using (var contextMenu = new ContextMenuStrip())
                using (var notifyIcon = new NotifyIcon())
                {
                    contextMenu.Items.Add(openText, null, (s, e) => ThreadManager.Instance.StartMainWindowThread());
                    contextMenu.Items.Add(new ToolStripSeparator());
                    contextMenu.Items.Add(exitText, null, (s, e) => Application.ExitThread());

                    notifyIcon.Icon = Icon.ExtractAssociatedIcon(Assembly.GetEntryAssembly().Location);
                    notifyIcon.Text = "ButeoPDF";
                    notifyIcon.ContextMenuStrip = contextMenu;
                    notifyIcon.DoubleClick += (s, e) => ThreadManager.Instance.StartMainWindowThread();
                    notifyIcon.Visible = true;

                    SessionEndingEventHandler onSessionEnding = (s, e) => Application.ExitThread();
                    SystemEvents.SessionEnding += onSessionEnding;

                    try
                    {
                        Application.Run();
                    }
                    finally
                    {
                        SystemEvents.SessionEnding -= onSessionEnding;
                        notifyIcon.Visible = false;
                    }
                }
            }
            catch (ThreadAbortException)
            {
                // Expected during application shutdown
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error in background tray thread");
            }
        }
    }
}
