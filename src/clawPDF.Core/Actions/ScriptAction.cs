using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using ButeoPDF.Core.Jobs;
using ButeoPDF.Core.Settings;
using ButeoPDF.Utilities;
using ButeoPDF.Utilities.Tokens;
using NLog;

namespace ButeoPDF.Core.Actions
{
    /// <summary>
    ///     Executes a script or executable after the conversion process.
    ///     The script receives the full paths to all created files and a string with user-configurable parameters as arguments
    /// </summary>
    public class ScriptAction : IAction, ICheckable
    {
        private const int ActionId = 14;
        private const int ScriptTimeoutMs = 10 * 60 * 1000;
        private static readonly System.Text.RegularExpressions.Regex TokenRegex =
            new System.Text.RegularExpressions.Regex("<[^<>]+>");

        private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

        /// <summary>
        ///     Calls the script
        /// </summary>
        /// <param name="job">The current job</param>
        /// <returns>An ActionResult to determine the success and a list of errors</returns>
        public ActionResult ProcessJob(IJob job)
        {
            Logger.Debug("Launched Script-Action");

            // an organisation can forbid scripts: checked again here, whatever the profile says
            if (ButeoPDF.Core.Policies.PolicyManager.Current.IsFeatureDisabled(ButeoPDF.Core.Policies.PolicyNames.DisableScripting))
            {
                Logger.Error("Scripts are disabled by policy.");
                return new ActionResult(ActionId, 999);
            }

            var actionResult = Check(job.Profile);
            if (!actionResult)
                return actionResult;

            string scriptFile;
            try
            {
                scriptFile = Path.GetFullPath(ComposeScriptPath(job.Profile.Scripting.ScriptFile, job.TokenReplacer));
            }
            catch (Exception ex) when (ex is ArgumentException || ex is NotSupportedException || ex is PathTooLongException)
            {
                Logger.Error(ex, "The script file path is not valid.");
                return new ActionResult(ActionId, 101);
            }

            var proc = new Process();

            proc.StartInfo.FileName = scriptFile;
            Logger.Debug("Script-File: " + proc.StartInfo.FileName);

            var parameters = ComposeScriptParameters(job.Profile.Scripting.ParameterString, job.OutputFiles,
                job.TokenReplacer);

            proc.StartInfo.Arguments = parameters;
            Logger.Debug("Script-Parameters: " + parameters);

            var scriptDir = Path.GetDirectoryName(scriptFile);
            if (scriptDir != null)
                proc.StartInfo.WorkingDirectory = scriptDir;
            Logger.Debug("Script-Working Directory: " + scriptDir);

            try
            {
                Logger.Debug("Launching script...");

                if (job.Profile.Scripting.HideProcess)
                {
                    proc.StartInfo.WindowStyle = ProcessWindowStyle.Hidden;
                }

                proc.Start();

                if (job.Profile.Scripting.WaitForScript)
                {
                    Logger.Debug("Waiting for script to end");
                    if (!proc.WaitForExit(ScriptTimeoutMs))
                    {
                        Logger.Error("The script did not end within " + ScriptTimeoutMs / 60000 + " minutes and is stopped.");
                        try
                        {
                            proc.Kill();
                        }
                        catch (Exception killEx) when (killEx is InvalidOperationException || killEx is System.ComponentModel.Win32Exception)
                        {
                            Logger.Warn(killEx, "The script could not be stopped.");
                        }

                        return new ActionResult(ActionId, 999);
                    }

                    Logger.Debug("Script execution ended");
                }
                else
                {
                    Logger.Debug("The script is executed in the background");
                }

                return new ActionResult();
            }

            catch (Exception ex)
            {
                Logger.Error("Exception while running the script file \"" + scriptFile + "\"\r\n" +
                             ex.Message);
                return new ActionResult(ActionId, 999);
            }
            finally
            {
                // a script that runs in the background keeps its own process; only our handle is released
                proc.Dispose();
            }
        }

        public ActionResult Check(ConversionProfile profile)
        {
            var actionResult = new ActionResult();

            if (profile.Scripting.Enabled)
            {
                var tokenReplacer = new TokenReplacer();
                tokenReplacer.AddToken(new EnvironmentToken());

                var scriptFile = ComposeScriptPath(profile.Scripting.ScriptFile, tokenReplacer);
                if (string.IsNullOrEmpty(scriptFile))
                {
                    Logger.Error("Missing script file.");
                    actionResult.Add(ActionId, 100);
                }
                else if (!FileUtil.Instance.IsValidFilename(scriptFile))
                {
                    Logger.Error("The script file \"" + scriptFile + "\" contains illegal characters.");
                    actionResult.Add(ActionId, 101);
                }
                //Skip check for network path
                else if (!scriptFile.StartsWith(@"\\") && !File.Exists(scriptFile))
                {
                    Logger.Error("The script file \"" + scriptFile + "\" does not exist.");
                    actionResult.Add(ActionId, 101);
                }
            }

            return actionResult;
        }

        public static string ComposeScriptPath(string path, TokenReplacer tokenReplacer)
        {
            var composedPath = tokenReplacer.ReplaceTokens(path);
            composedPath = FileUtil.Instance.MakeValidFolderName(composedPath);

            return composedPath;
        }

        public static string ComposeScriptParameters(string parameterString, IList<string> outputFiles,
            TokenReplacer tokenReplacer)
        {
            var composedParameters = new StringBuilder();
            // token values (e.g. the document title) come from outside: a quote in them must not end an argument
            var parameters = TokenRegex.Replace(parameterString ?? "",
                m => tokenReplacer.ReplaceTokens(m.Value).Replace("\"", "\\\""));
            composedParameters.Append(parameters + " ");

            composedParameters.Append(string.Join(" ", outputFiles.Select(s => "\"" + Path.GetFullPath(s) + "\"")));

            return composedParameters.ToString();
        }
    }
}