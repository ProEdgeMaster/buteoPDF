using System;
using System.Runtime.InteropServices;

namespace ButeoPDF.Utilities
{
    /// <summary>
    ///     Restricts where native libraries are searched: the application folder and System32 only.
    ///     The current directory and the PATH are no longer used, which closes DLL planting through a writable folder.
    ///     Call it as early as possible in every executable.
    /// </summary>
    public static class DllSearchHardening
    {
        private const uint LOAD_LIBRARY_SEARCH_APPLICATION_DIR = 0x00000200;
        private const uint LOAD_LIBRARY_SEARCH_SYSTEM32 = 0x00000800;

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetDefaultDllDirectories(uint directoryFlags);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool SetDllDirectory(string lpPathName);

        public static void Apply()
        {
            try
            {
                // an empty string removes the current directory from the search order
                SetDllDirectory("");
                SetDefaultDllDirectories(LOAD_LIBRARY_SEARCH_APPLICATION_DIR | LOAD_LIBRARY_SEARCH_SYSTEM32);
            }
            catch (Exception ex) when (ex is EntryPointNotFoundException || ex is DllNotFoundException)
            {
                System.Diagnostics.Trace.TraceWarning("DLL search hardening is not available: " + ex.Message);
            }
        }
    }
}
