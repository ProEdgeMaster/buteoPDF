using System;
using System.Runtime.InteropServices;

namespace clawSoft.clawPDF.Core.Helper
{
    /// <summary>A place that keeps secrets for the current user (the Windows Credential Manager in production).</summary>
    public interface ICredentialStore
    {
        /// <summary>Reads a generic credential. The user name can be empty; the password is the secret.</summary>
        bool TryRead(string target, out string userName, out string password);
    }

    /// <summary>
    ///     The Windows Credential Manager (generic credentials of the current user, protected by DPAPI).
    ///     Credentials are created with the Credential Manager, cmdkey or Manage-ButeoCredential.ps1.
    /// </summary>
    public class WindowsCredentialStore : ICredentialStore
    {
        private const int CredTypeGeneric = 1;

        public bool TryRead(string target, out string userName, out string password)
        {
            userName = null;
            password = null;
            if (string.IsNullOrEmpty(target)) return false;

            IntPtr buffer;
            if (!CredReadW(target, CredTypeGeneric, 0, out buffer))
                return false; // not found (or not allowed): the caller asks the user instead

            try
            {
                var credential = (Credential)Marshal.PtrToStructure(buffer, typeof(Credential));
                userName = credential.UserName ?? "";
                password = credential.CredentialBlobSize > 0 && credential.CredentialBlob != IntPtr.Zero
                    ? Marshal.PtrToStringUni(credential.CredentialBlob, (int)credential.CredentialBlobSize / 2)
                    : "";
                return true;
            }
            finally
            {
                CredFree(buffer);
            }
        }

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool CredReadW(string target, int type, int flags, out IntPtr credential);

        [DllImport("advapi32.dll")]
        private static extern void CredFree(IntPtr buffer);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct Credential
        {
            public uint Flags;
            public uint Type;
            public string TargetName;
            public string Comment;
            public System.Runtime.InteropServices.ComTypes.FILETIME LastWritten;
            public uint CredentialBlobSize;
            public IntPtr CredentialBlob;
            public uint Persist;
            public uint AttributeCount;
            public IntPtr Attributes;
            public string TargetAlias;
            public string UserName;
        }
    }
}
