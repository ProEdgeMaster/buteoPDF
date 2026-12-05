using ButeoPDF.Utilities;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Windows.Forms;
using static clawPDF.Bridge.ProcessExtensions;

namespace clawPDF.Bridge
{
    internal class Program
    {
        private static string filePath = Path.GetDirectoryName(Application.ExecutablePath) + @"\NetworkPrinter.bin";

        private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("ButeoPDF.Bridge.Logon.v1");

        private static void Main(string[] args)
        {
            ButeoPDF.Utilities.DllSearchHardening.Apply();

            var clp = new CommandLineParser(args);

            var showUsage = true;

            if (clp.HasArgument("Networkprinter"))
            {
                showUsage = false;

                try
                {
                    switch (clp.GetArgument("Networkprinter").ToLower())
                    {
                        case "enable":
                            Console.WriteLine("");
                            Console.WriteLine("> Use only an account with the minimum required permissions");
                            Console.WriteLine("");
                            string username = clp.GetArgument("Username");
                            string domain = ".";
                            if (clp.HasArgument("Domain")) domain = !string.IsNullOrEmpty(clp.GetArgument("Domain")) ? clp.GetArgument("Domain") : ".";
                            Console.Write("Enter the password of the user '" + username + "': ");
                            string password = GetPassword();
                            Console.Write("Repeat the password of the user '" + username + "': ");
                            string repeat = GetPassword();
                            if (password == repeat)
                            {
                                SaveLogon(username, domain, password);
                                Console.WriteLine("");
                                Console.WriteLine("> Authentication validation");
                                IntPtr token = IntPtr.Zero;

                                if (LogonUserW(username, domain, password, (int)LOGON_TYPE.LOGON32_LOGON_NETWORK, (int)LOGON_PROVIDER.LOGON32_PROVIDER_DEFAULT, out token))
                                {
                                    Console.WriteLine("");
                                    Console.WriteLine("Network printing was set up successfully");
                                }
                                else
                                {
                                    Console.WriteLine("");
                                    Console.WriteLine("Incorrect credentials");
                                }
                            }
                            else
                            {
                                Console.WriteLine("");
                                Console.Write("Error: Password doesn't match");
                            }
                            break;

                        case "disable":
                            DeleteLogon();
                            break;

                        default:
                            showUsage = true;
                            break;
                    }
                }
                catch
                {
                    showUsage = true;
                    Environment.ExitCode = 1;
                }
            }

            if (clp.HasArgument("INFODATAFILE"))
            {
                showUsage = false;
                try
                {
                    string infFile = clp.GetArgument("INFODATAFILE");

                    // Started by the print monitor (SYSTEM) the identity and the kind of job come from its command line,
                    // which only SYSTEM can write. The .inf is in a folder the user controls, so nothing in it decides who
                    // the program runs as. Started without them as SYSTEM: refused.
                    var isSystem = WindowsIdentity.GetCurrent().IsSystem;
                    var fromMonitor = clp.HasArgument("JOBLOCAL");
                    if (isSystem && !fromMonitor)
                    {
                        Console.Error.WriteLine("Refused: the job type is missing.");
                        Environment.ExitCode = 1;
                        return;
                    }

                    if (File.Exists(infFile))
                    {
                        if (fromMonitor)
                        {
                            var local = clp.GetArgument("JOBLOCAL") == "1";
                            if (local)
                            {
                                var sid = clp.HasArgument("JOBUSERSID") ? clp.GetArgument("JOBUSERSID") : null;
                                if (string.IsNullOrEmpty(sid) || !InfIsTrusted(infFile, new SecurityIdentifier(sid), false))
                                {
                                    Console.Error.WriteLine("Refused: the control file is not trusted.");
                                    Environment.ExitCode = 1;
                                    return;
                                }

                                var dir = Path.GetDirectoryName(Application.ExecutablePath);
                                StartProcessAsUser(null, dir + @"\" + "ButeoPDF.exe",
                                    dir + @"\" + "ButeoPDF.exe" + " /INFODATAFILE=" + "\"" + infFile + "\"", dir, true, sid);
                            }
                            else
                            {
                                if (!InfIsTrusted(infFile, null, true))
                                {
                                    Console.Error.WriteLine("Refused: the control file is not trusted.");
                                    Environment.ExitCode = 1;
                                    return;
                                }

                                StartAsNetworkPrinter(infFile);
                            }
                        }
                        else
                        {
                            // started by hand, with the rights of whoever started it
                            Dictionary<string, Dictionary<string, string>> iniData = ReadIniFile(infFile);
                            string clientComputer = iniData["0"]["ClientComputer"];
                            if (clientComputer.ToLower() == Environment.MachineName.ToLower())
                                StartAsPrintedUser(infFile);
                            else
                                StartAsNetworkPrinter(infFile);
                        }
                    }
                    Environment.Exit(0);
                }
                catch (Exception ex)
                {
                    Console.WriteLine(ex);
                    Environment.ExitCode = 1;
                }
            }

            if (showUsage) Usage();
        }

        private static void Usage()
        {
            Console.WriteLine("ButeoPDF.Bridge " + Assembly.GetExecutingAssembly().GetName().Version);
            Console.WriteLine();
            Console.WriteLine("usage:");
            Console.WriteLine("ButeoPDF.Bridge.exe [/Networkprinter=Enable|Disable /Username=user [/Domain=domain]]");
        }

        private static string GetPassword()
        {
            string password = "";
            ConsoleKeyInfo key;

            while ((key = Console.ReadKey(true)).Key != ConsoleKey.Enter)
            {
                if (key.Key == ConsoleKey.Backspace && password.Length > 0)
                {
                    password = password.Remove(password.Length - 1);
                    Console.Write("\b \b");
                }
                else if (!char.IsControl(key.KeyChar))
                {
                    password += key.KeyChar;
                    Console.Write("*");
                }
            }

            if (string.IsNullOrEmpty(password))
            {
                Console.WriteLine("");
                Console.WriteLine("Password cannot be empty.");
                Environment.Exit(1);
            }

            Console.WriteLine("");

            return password;
        }

        private static void SaveLogon(string username, string domain, string password)
        {
            byte[] data = Encoding.UTF8.GetBytes($"{domain},{username},{password}");
            byte[] encryptedData = ProtectedData.Protect(data, Entropy, DataProtectionScope.LocalMachine);
            File.WriteAllBytes(filePath, encryptedData);

            FileSecurity fileSecurity = new FileSecurity(filePath, AccessControlSections.None);
            fileSecurity.SetAccessRuleProtection(true, false);

            AuthorizationRuleCollection rules = fileSecurity.GetAccessRules(true, true, typeof(SecurityIdentifier));
            foreach (AuthorizationRule rule in rules)
            {
                if (rule is FileSystemAccessRule fsRule)
                {
                    fileSecurity.RemoveAccessRule(fsRule);
                }
            }

            IdentityReference builtinAdministrators = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
            FileSystemAccessRule builtinAdministratorsRule = new FileSystemAccessRule(
                builtinAdministrators,
                FileSystemRights.FullControl,
                AccessControlType.Allow);

            fileSecurity.AddAccessRule(builtinAdministratorsRule);

            File.SetAccessControl(filePath, fileSecurity);
        }

        private static void DeleteLogon()
        {
            if (File.Exists(filePath))
            {
                File.Delete(filePath);
                Console.WriteLine("");
                Console.WriteLine("Network printing was deleted successfully.");
            }
        }

        /// <summary>
        ///     True if the control file can be believed: it is not a link, and it was created by the user of the job (or by
        ///     an administrator) for a local job, or by SYSTEM or an administrator and not writable by anyone else for a job
        ///     from the network. The file is opened once and checked through that handle.
        /// </summary>
        private static bool InfIsTrusted(string infFile, SecurityIdentifier jobUser, bool network)
        {
            if ((File.GetAttributes(infFile) & FileAttributes.ReparsePoint) != 0)
                return false;

            var system = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);
            var administrators = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);

            using (var fs = new FileStream(infFile, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                var security = fs.GetAccessControl();
                var owner = security.GetOwner(typeof(SecurityIdentifier)) as SecurityIdentifier;
                if (owner == null)
                    return false;

                if (!network)
                    return owner.Equals(jobUser) || owner.Equals(administrators);

                if (!owner.Equals(system) && !owner.Equals(administrators))
                    return false;

                const FileSystemRights writeRights = FileSystemRights.WriteData | FileSystemRights.AppendData |
                                                     FileSystemRights.WriteAttributes |
                                                     FileSystemRights.WriteExtendedAttributes |
                                                     FileSystemRights.Delete | FileSystemRights.ChangePermissions |
                                                     FileSystemRights.TakeOwnership;
                foreach (FileSystemAccessRule rule in security.GetAccessRules(true, true, typeof(SecurityIdentifier)))
                {
                    if (rule.AccessControlType != AccessControlType.Allow)
                        continue;
                    var who = (SecurityIdentifier)rule.IdentityReference;
                    if (who.Equals(system) || who.Equals(administrators))
                        continue;
                    if ((rule.FileSystemRights & writeRights) != 0)
                        return false;
                }
            }

            return true;
        }

        private static Dictionary<string, Dictionary<string, string>> ReadIniFile(string filePath)
        {
            Dictionary<string, Dictionary<string, string>> iniData = new Dictionary<string, Dictionary<string, string>>();
            string currentSection = "";

            foreach (string line in File.ReadAllLines(filePath))
            {
                string trimmedLine = line.Trim();

                if (trimmedLine.StartsWith("[") && trimmedLine.EndsWith("]"))
                {
                    currentSection = trimmedLine.Substring(1, trimmedLine.Length - 2);
                    iniData[currentSection] = new Dictionary<string, string>();
                }
                else if (!string.IsNullOrEmpty(trimmedLine) && !trimmedLine.StartsWith(";"))
                {
                    int equalsIndex = trimmedLine.IndexOf('=');
                    if (equalsIndex >= 0)
                    {
                        string key = trimmedLine.Substring(0, equalsIndex).Trim();
                        string value = trimmedLine.Substring(equalsIndex + 1).Trim();
                        iniData[currentSection][key] = value;
                    }
                }
            }

            return iniData;
        }

        private static void StartAsPrintedUser(string infFile)
        {
            Dictionary<string, Dictionary<string, string>> iniData = ReadIniFile(infFile);
            string username = iniData["0"]["Username"];
            StartProcessAsUser(username, Path.GetDirectoryName(Application.ExecutablePath) + @"\" + "ButeoPDF.exe", Path.GetDirectoryName(Application.ExecutablePath) + @"\" + "ButeoPDF.exe" + " /INFODATAFILE=" + "\"" + infFile + "\"", Path.GetDirectoryName(Application.ExecutablePath), true);
        }

        private static void StartAsNetworkPrinter(string infFile)
        {
            try
            {
                byte[] encryptedData = File.ReadAllBytes(filePath);
                byte[] data;
                try
                {
                    data = ProtectedData.Unprotect(encryptedData, Entropy, DataProtectionScope.LocalMachine);
                }
                catch (CryptographicException)
                {
                    // file written by an older version without entropy
                    data = ProtectedData.Unprotect(encryptedData, null, DataProtectionScope.LocalMachine);
                }
                string[] credentials = Encoding.UTF8.GetString(data).Split(',');
                string domain = credentials[0];
                string username = credentials[1];
                string password = credentials[2];

                FileInfo infFileInfo = new FileInfo(infFile);

                FileSecurity infFileSecurity = infFileInfo.GetAccessControl();
                FileSystemAccessRule infRule = new FileSystemAccessRule(
                    username,
                    FileSystemRights.FullControl,
                    AccessControlType.Allow);

                infFileSecurity.AddAccessRule(infRule);
                infFileInfo.SetAccessControl(infFileSecurity);

                FileInfo psFileInfo = new FileInfo(infFile.Replace(".inf", ".ps"));

                FileSecurity psFileSecurity = psFileInfo.GetAccessControl();
                FileSystemAccessRule psRule = new FileSystemAccessRule(
                    username,
                    FileSystemRights.FullControl,
                    AccessControlType.Allow);

                psFileSecurity.AddAccessRule(psRule);
                psFileInfo.SetAccessControl(psFileSecurity);

                if (String.IsNullOrEmpty(domain)) domain = Environment.MachineName;

                ProcessStartInfo startInfo = new ProcessStartInfo();
                startInfo.LoadUserProfile = true;
                startInfo.CreateNoWindow = true;
                startInfo.FileName = Path.GetDirectoryName(Application.ExecutablePath) + @"\" + "ButeoPDF.exe";
                startInfo.Arguments = "/INFODATAFILE=" + "\"" + infFile + "\"";
                startInfo.UseShellExecute = false;
                startInfo.WorkingDirectory = Path.GetDirectoryName(Application.ExecutablePath);
                startInfo.UserName = username;
                startInfo.Password = SecureStringHelper.ConvertToSecureString(password);
                startInfo.Domain = domain;

                Process.Start(startInfo);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("ButeoPDF.Bridge StartAsNetworkPrinter error: " + ex);
                Environment.ExitCode = 1;
            }
        }
    }

    public static class SecureStringHelper
    {
        public static System.Security.SecureString ConvertToSecureString(string password)
        {
            System.Security.SecureString securePassword = new System.Security.SecureString();
            foreach (char c in password)
            {
                securePassword.AppendChar(c);
            }
            return securePassword;
        }
    }
}