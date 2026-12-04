using System;
using System.IO;
using System.Linq;
using System.Runtime;
using System.ServiceProcess;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using ButeoPDF.Assistants;
using ButeoPDF.Core.Settings.Enums;
using ButeoPDF.Helper;
using ButeoPDF.Shared.Helper;
using ButeoPDF.Shared.Helper.Logging;
using ButeoPDF.Startup;
using ButeoPDF.Threading;
using ButeoPDF.Utilities.Communication;
using ButeoPDF.Utilities.Registry;
using NLog;
using Application = System.Windows.Forms.Application;

namespace ButeoPDF
{
    public partial class App
    {
        private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

        static App()
        {
            ButeoPDF.Utilities.DllSearchHardening.Apply();
        }

        public App()
        {
            InitializeComponent();
            Application.EnableVisualStyles();
        }

        private void App_OnStartup(object sender, StartupEventArgs e)
        {
            var profileDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "ButeoPDF", "JitProfile");
            Directory.CreateDirectory(profileDir);
            ProfileOptimization.SetProfileRoot(profileDir);
            ProfileOptimization.StartProfile("ButeoPDF.profile");

            var globalMutex = new GlobalMutex("ButeoPDF-137a7751-1070-4db4-a407-83c1625762c7");
            globalMutex.Acquire();

            AppDomain.CurrentDomain.UnhandledException += CurrentDomain_UnhandledException;

            Thread.CurrentThread.Name = "ProgramThread";

            try
            {
                LoggingHelper.InitFileLogger("ButeoPDF", LoggingLevel.Error);
                ThemeHelper.CurrentTheme = SettingsHelper.Settings.ApplicationSettings.Theme;
                ThemeHelper.ChangeTheme();
                RunApplication(e.Args);
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "There was an error while starting ButeoPDF");
            }
            finally
            {
                if (string.Join(" ", e.Args).ToLower().Contains("/printfile="))
                {
                    var defaultProfile = RegistryUtility.ReadRegistryValue(@"Software\buteoPDF\Batch", "DefaultProfileGuid");

                    globalMutex.Release();
                    Logger.Debug("Ending ButeoPDF");

                    if (!string.IsNullOrEmpty(defaultProfile))
                    {
                        Thread.Sleep(5000);
                        var settings = SettingsHelper.Settings;
                        var printerDefaultProfileGuid = RegistryUtility.ReadRegistryValue(@"Software\buteoPDF\Batch", "PrinterDefaultProfileGuid");
                        var primaryPrinter = settings.ApplicationSettings.PrimaryPrinter;
                        settings.ApplicationSettings.LastUsedProfileGuid = defaultProfile;
                        RegistryUtility.DeleteRegistryValue(@"Software\buteoPDF\Batch", "DefaultProfileGuid");
                        RegistryUtility.DeleteRegistryValue(@"Software\buteoPDF\Batch", "PrinterDefaultProfileGuid");

                        foreach (var printer in settings.ApplicationSettings.PrinterMappings)
                        {
                            if (printer.PrinterName == primaryPrinter)
                            {
                                printer.ProfileGuid = printerDefaultProfileGuid;
                            }
                        }

                        SettingsHelper.ApplySettings(settings);
                        SettingsHelper.SaveSettings();
                    }
                }

                Environment.Exit(0);
            }
        }

        private void RunApplication(string[] commandLineArguments)
        {
            CheckSpoolerRunning();

            // Must be done before the other checks to initialize the translator
            SettingsHelper.Init();

            // Check translations and Ghostscript. Exit if there is a problem
            CheckInstallation();

            var appStartFactory = new AppStartFactory();
            var appStart = appStartFactory.CreateApplicationStart(commandLineArguments);

            // PrintFile needs to be started before initializing the JonbInfoQueue
            if (appStart is PrintFileStart)
            {
                appStart.Run();
                return;
            }

            Logger.Debug("Starting ButeoPDF");

            if (commandLineArguments.Length > 0)
                Logger.Info("Command Line parameters: \r\n" + string.Join(" ", commandLineArguments));

            if (!InitializeJobInfoQueue())
                return;

            // Start the application
            appStart.Run();

            Logger.Debug("Waiting for all threads to finish");
            ThreadManager.Instance.WaitForThreadsAndShutdown(this);
        }

        private void CheckSpoolerRunning()
        {
            var spoolerController = new ServiceController("spooler");
            if (spoolerController.Status != ServiceControllerStatus.Running)
            {
                Logger.Error("Spooler service is not running. Exiting...");
                var message =
                    "The Windows spooler service is not running. Please start the spooler first.\r\n\r\nProgram exiting now.";
                const string caption = @"ButeoPDF";
                MessageBox.Show(message, caption, MessageBoxButton.OK, MessageBoxImage.Error);
                Environment.Exit(1);
            }
        }

        private bool InitializeJobInfoQueue()
        {
            JobInfoQueue.Init();

            if (!JobInfoQueue.Instance.SpoolFolderIsAccessible())
            {
                var repairSpoolFolderAssistant = new RepairSpoolFolderAssistant();
                return repairSpoolFolderAssistant.TryRepairSpoolPath();
            }

            return true;
        }

        private void CheckInstallation()
        {
            if (TranslationHelper.Instance.TranslationPath == null)
            {
                MessageBox.Show(@"Could not find any translation. Please reinstall ButeoPDF.",
                    @"Translations missing");
                Shutdown(1);
            }

            // Verfiy that Ghostscript is installed and exit if not
            //EnsureGhoscriptIsInstalled();

            // Verify that clawPDF printers are installed
            EnsurePrinterIsInstalled();
        }

        private void EnsurePrinterIsInstalled()
        {
            var repairPrinterAssistant = new RepairPrinterAssistant();

            if (repairPrinterAssistant.IsRepairRequired())
            {
                var printers =
                    SettingsHelper.Settings.ApplicationSettings.PrinterMappings.Select(mapping => mapping.PrinterName);
                if (!repairPrinterAssistant.TryRepairPrinter(printers)) Environment.Exit(1);
            }
        }

        private void CurrentDomain_UnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            var ex = (Exception)e.ExceptionObject;
            Logger.Fatal(ex, "Uncaught exception, IsTerminating: {0}", e.IsTerminating);
        }

        private void Application_DispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            Logger.Error(e.Exception, "Uncaught exception in WPF thread");

            e.Handled = true;
            Current.Shutdown(1);
        }
    }
}