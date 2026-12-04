using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.ServiceProcess;
using System.Threading;
using System.Windows.Forms;
using ButeoPDF.SetupHelper.Helper;
using ButeoPDF.Shared.Helper;

namespace ButeoPDF.SetupHelper.Driver
{
    internal class Actions
    {
        public static bool CheckIfPrinterNotInstalled()
        {
            bool resultCode;
            clawPDFInstaller installer = new clawPDFInstaller();
            try
            {
                if (installer.IsclawPDFPrinterInstalled())
                    resultCode = true;
                else
                    resultCode = false;
            }
            finally
            { }
            return resultCode;
        }

        public static bool AddPrinter(string name)
        {
            bool resultCode;
            clawPDFInstaller installer = new clawPDFInstaller();
            try
            {
                if (installer.AddCustomclawPDFPrinter(name))
                {
                    resultCode = true;
                    Spooler.stop();
                    Spooler.start();
                }
                else
                    resultCode = false;
            }
            finally
            { }
            return resultCode;
        }

        public static bool RemovePrinter(string name)
        {
            bool resultCode;
            clawPDFInstaller installer = new clawPDFInstaller();
            try
            {
                if (installer.DeleteCustomclawPDFPrinter(name))
                    resultCode = true;
                else
                    resultCode = false;
            }
            finally
            { }
            return resultCode;
        }

        public static bool IsRepairRequired()
        {
            var printerHelper = new PrinterHelper();
            return !printerHelper.GetclawPDFPrinters().Any();
        }

        public static void WaitForPrintSpooler()
        {
            ButeoPDF.Utilities.PrintSpoolerHelper.WaitUntilRunning();
        }

        public static bool InstallclawPDFPrinter()
        {
            bool printerInstalled;
            string clawmonpath;
            Utilities.OsHelper osHelper = new Utilities.OsHelper();
            clawPDFInstaller installer = new clawPDFInstaller();
            try
            {
                if (Environment.Is64BitOperatingSystem && !osHelper.IsArm64())
                {
                    clawmonpath = Path.GetDirectoryName(Application.ExecutablePath) + @"\clawmon\x64\";
                }
                else if (!Environment.Is64BitOperatingSystem && !osHelper.IsArm64())
                {
                    clawmonpath = Path.GetDirectoryName(Application.ExecutablePath) + @"\clawmon\x86\";
                }
                else if (osHelper.IsArm64())
                {
                    clawmonpath = Path.GetDirectoryName(Application.ExecutablePath) + @"\clawmon\arm64\";
                }
                else
                {
                    clawmonpath = Path.GetDirectoryName(Application.ExecutablePath) + @"\clawmon\x64\";
                }

                if (installer.InstallclawPDFPrinter(clawmonpath, "ButeoPDF.exe"))
                    printerInstalled = true;
                else
                    printerInstalled = false;
            }
            finally
            { }
            return printerInstalled;
        }

        public static bool UninstallclawPDFPrinter()
        {
            bool printerUninstalled;
            clawPDFInstaller installer = new clawPDFInstaller();
            try
            {
                if (installer.UninstallclawPDFPrinter())
                    printerUninstalled = true;
                else
                    printerUninstalled = true;
            }
            finally
            { }
            return printerUninstalled;
        }
    }
}