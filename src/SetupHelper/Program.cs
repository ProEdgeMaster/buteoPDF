using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using Microsoft.Win32;
using ButeoPDF.SetupHelper.Driver;
using ButeoPDF.Utilities;

namespace ButeoPDF.SetupHelper
{
    internal class Program
    {
        private static void Main(string[] args)
        {
            ButeoPDF.Utilities.DllSearchHardening.Apply();

            var showUsage = true;

            var clp = new CommandLineParser(args);

            if (clp.HasArgument("Driver"))
            {
                showUsage = false;
                try
                {
                    switch (clp.GetArgument("Driver").ToLower())
                    {
                        case "add":

                            Actions.InstallclawPDFPrinter();
                            for (int i = 0; i < 3; i++)
                            {
                                if (Actions.IsRepairRequired())
                                {
                                    Actions.UninstallclawPDFPrinter();
                                    Actions.WaitForPrintSpooler();
                                    Actions.InstallclawPDFPrinter();
                                }
                            }
                            break;

                        case "remove":
                            Actions.UninstallclawPDFPrinter();
                            break;

                        default:
                            showUsage = true;
                            break;
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine(ex);
                    Environment.ExitCode = 1;
                }
            }

            if (clp.HasArgument("Printer"))
            {
                showUsage = false;
                try
                {
                    string name = clp.GetArgument("Name");
                    switch (clp.GetArgument("Printer").ToLower())
                    {
                        case "add":
                            Actions.AddPrinter(name);
                            break;

                        case "remove":
                            Actions.RemovePrinter(name);
                            break;

                        default:
                            showUsage = true;
                            break;
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine(ex);
                    Environment.ExitCode = 1;
                }
            }

            if (clp.HasArgument("FileExtensions"))
            {
                showUsage = false;
                try
                {
                    switch (clp.GetArgument("FileExtensions").ToLower())
                    {
                        case "add":
                            AddExplorerIntegration();
                            break;

                        case "remove":
                            RemoveExplorerIntegration();
                            break;

                        default:
                            showUsage = true;
                            break;
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine(ex);
                    Environment.ExitCode = 1;
                }
            }

            if (clp.HasArgument("ComInterface"))
            {
                showUsage = false;
                try
                {
                    switch (clp.GetArgument("ComInterface").ToLower())
                    {
                        case "register":
                            RegisterComInterface();
                            break;

                        case "unregister":
                            UnregisterComInterface();
                            break;

                        default:
                            showUsage = true;
                            break;
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine(ex);
                    Environment.ExitCode = 1;
                }
            }

            if (clp.HasArgument("AuditFolder"))
            {
                showUsage = false;
                try
                {
                    switch (clp.GetArgument("AuditFolder").ToLower())
                    {
                        case "create":
                            AuditFolders.Create();
                            break;

                        case "cleanspool":
                            AuditFolders.CleanSpool();
                            break;

                        default:
                            showUsage = true;
                            break;
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine(ex);
                    Environment.ExitCode = 1;
                }
            }

            if (clp.HasArgument("Ngen"))
            {
                showUsage = false;
                try
                {
                    switch (clp.GetArgument("Ngen").ToLower())
                    {
                        case "install":
                            InstallNgenImages();
                            break;

                        case "uninstall":
                            UninstallNgenImages();
                            break;

                        default:
                            showUsage = true;
                            break;
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine(ex);
                    Environment.ExitCode = 1;
                }
            }

            if (showUsage)
                Usage();
        }

        private static void Usage()
        {
            Console.WriteLine("SetupHelper " + Assembly.GetExecutingAssembly().GetName().Version);
            Console.WriteLine();
            Console.WriteLine("usage:");
            Console.WriteLine("SetupHelper.exe [/Printer=Add|Remove /Name=Printer] [/FileExtensions=Add|Remove] [/ComInterface=Register|Unregister] [/AuditFolder=Create|CleanSpool] [/Ngen=Install|Uninstall]");
        }

        private static void AddExplorerIntegration()
        {
            if (Environment.Is64BitOperatingSystem)
            {
                CallRegAsmForShellWow6432("clawPDFShell.dll", "/codebase");
            }
            CallRegAsmForShell("clawPDFShell.dll", "/codebase");
        }

        private static void RemoveExplorerIntegration()
        {
            if (Environment.Is64BitOperatingSystem)
            {
                CallRegAsmForShellWow6432("clawPDFShell.dll", "/unregister");
            }
            CallRegAsmForShell("clawPDFShell.dll", "/unregister");
        }

        private static void RegisterComInterface()
        {
            if (Environment.Is64BitOperatingSystem)
            {
                CallRegAsmForShellWow6432("ButeoPDF.exe", "/codebase /tlb");
            }
            CallRegAsmForShell("ButeoPDF.exe", "/codebase /tlb");
        }

        private static void UnregisterComInterface()
        {
            if (Environment.Is64BitOperatingSystem)
            {
                CallRegAsmForShellWow6432("ButeoPDF.exe", "/unregister");
            }
            CallRegAsmForShell("ButeoPDF.exe", "/unregister");
        }

        private static void CallRegAsmForShellWow6432(string fileName, string parameters)
        {
            var regAsmPathWow6432 = GetRegAsmPathWow6432();

            var appDir = GetApplicationDirectory();
            var shellDll = Path.Combine(appDir, fileName);

            var shellExecuteHelper = new ShellExecuteHelper();

            var paramString = $"\"{shellDll}\" {parameters}";
            Console.WriteLine(regAsmPathWow6432 + " " + paramString);

            var result = shellExecuteHelper.RunAsAdmin(regAsmPathWow6432, paramString);
            Console.WriteLine(result.ToString());
        }

        private static void CallRegAsmForShell(string fileName, string parameters)
        {
            var regAsmPath = GetRegAsmPath();

            var appDir = GetApplicationDirectory();
            var shellDll = Path.Combine(appDir, fileName);

            var shellExecuteHelper = new ShellExecuteHelper();

            var paramString = $"\"{shellDll}\" {parameters}";
            Console.WriteLine(regAsmPath + " " + paramString);

            var result = shellExecuteHelper.RunAsAdmin(regAsmPath, paramString);
            Console.WriteLine(result.ToString());
        }

        private static void InstallNgenImages()
        {
            RunNgenForAssemblies("install");
        }

        private static void UninstallNgenImages()
        {
            RunNgenForAssemblies("uninstall");
        }

        private static void RunNgenForAssemblies(string action)
        {
            var ngenPath = GetDotNetFrameworkToolPath("ngen.exe");
            if (!File.Exists(ngenPath))
            {
                Console.WriteLine("ngen.exe not found at: " + ngenPath);
                return;
            }

            var appDir = GetApplicationDirectory();
            var targets = new[] { "ButeoPDF.exe", "ButeoPDF.Bridge.exe" };

            foreach (var target in targets)
            {
                var fullPath = Path.Combine(appDir, target);
                if (!File.Exists(fullPath))
                    continue;

                var psi = new ProcessStartInfo
                {
                    FileName = ngenPath,
                    Arguments = $"{action} \"{fullPath}\" /nologo",
                    UseShellExecute = false,
                    CreateNoWindow = true
                };

                Console.WriteLine($"{ngenPath} {psi.Arguments}");
                using (var proc = Process.Start(psi))
                {
                    proc?.WaitForExit(120000);
                }
            }
        }

        private static string GetRegAsmPathWow6432()
        {
            return GetDotNetFrameworkToolPath("RegAsm.exe", wow6432: true);
        }

        private static string GetRegAsmPath()
        {
            return GetDotNetFrameworkToolPath("RegAsm.exe", wow6432: false);
        }

        private static string GetDotNetFrameworkToolPath(string toolName, bool wow6432 = false)
        {
            var regPath = wow6432
                ? @"HKEY_LOCAL_MACHINE\SOFTWARE\Wow6432Node\Microsoft\.NETFramework"
                : @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\.NETFramework";

            Console.WriteLine(regPath);

            var dotNetPath = Registry.GetValue(regPath, "InstallRoot", null)?.ToString();

            if (string.IsNullOrEmpty(dotNetPath))
                throw new InvalidOperationException("Cannot find .Net Framework in HKLM\\" + regPath);

            return Path.Combine(dotNetPath, "v4.0.30319", toolName);
        }

        private static string GetApplicationDirectory()
        {
            return new AssemblyHelper().GetCurrentAssemblyDirectory();
        }
    }
}