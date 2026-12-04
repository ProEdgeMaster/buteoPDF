<#
.SYNOPSIS
    Creates, lists and removes the passwords that ButeoPDF looks up in the Windows Credential Manager.

.DESCRIPTION
    ButeoPDF settings can be exported and copied to other computers WITHOUT passwords. A profile with automatic saving
    cannot ask for a password, so it reads it from the Credential Manager of the current user instead:
        ButeoPDF/<Kind>/<profile name>   only for that profile
        ButeoPDF/<Kind>                  for every profile
    Kind: FTP, SMTP, PdfOwner, PdfUser, Certificate (password of the signature certificate) or TimeServer
    (the credential user name is the time server login).

    Credentials belong to ONE user (they are protected with that user's DPAPI key), so run this as the user that will
    convert documents, for example from a logon script that gets the secret from a protected source (a vault, Intune
    remediation). Do not put passwords in Group Policy or in scripts stored on shares: both can be read by many users.
    The password is read as a secure string; it is never passed on the command line.

.PARAMETER Action
    Set (default), List or Remove.
.PARAMETER Kind
    FTP, SMTP, PdfOwner, PdfUser, Certificate or TimeServer.
.PARAMETER ProfileName
    The conversion profile; leave it out to create the credential for every profile.
.PARAMETER UserName
    Optional. For TimeServer it is the login name.
.PARAMETER Persist
    LocalMachine (default: stays on this computer) or Enterprise (roams with the domain profile).
.EXAMPLE
    .\Manage-ButeoCredential.ps1 -Kind FTP -ProfileName "Contabilidade"
.EXAMPLE
    .\Manage-ButeoCredential.ps1 -Action List
.EXAMPLE
    .\Manage-ButeoCredential.ps1 -Action Remove -Kind FTP -ProfileName "Contabilidade"
#>
[CmdletBinding(SupportsShouldProcess)]
param(
    [ValidateSet('Set', 'List', 'Remove')][string]$Action = 'Set',
    [ValidateSet('FTP', 'SMTP', 'PdfOwner', 'PdfUser', 'Certificate', 'TimeServer')][string]$Kind,
    [string]$ProfileName,
    [string]$UserName = '',
    [SecureString]$Password,
    [ValidateSet('LocalMachine', 'Enterprise')][string]$Persist = 'LocalMachine'
)

$ErrorActionPreference = 'Stop'

Add-Type -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

public static class ButeoCred
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct CREDENTIAL
    {
        public uint Flags; public uint Type; public string TargetName; public string Comment;
        public System.Runtime.InteropServices.ComTypes.FILETIME LastWritten;
        public uint CredentialBlobSize; public IntPtr CredentialBlob; public uint Persist;
        public uint AttributeCount; public IntPtr Attributes; public string TargetAlias; public string UserName;
    }
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern bool CredWriteW(ref CREDENTIAL c, uint flags);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern bool CredDeleteW(string target, int type, int flags);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern bool CredEnumerateW(string filter, int flags, out int count, out IntPtr credentials);
    [DllImport("advapi32.dll")] private static extern void CredFree(IntPtr buffer);

    public static void Write(string target, string user, IntPtr unicodePassword, int passwordChars, uint persist)
    {
        var blob = Marshal.AllocHGlobal(passwordChars * 2 + 2);
        try
        {
            byte[] raw = new byte[passwordChars * 2];
            Marshal.Copy(unicodePassword, raw, 0, raw.Length);
            Marshal.Copy(raw, 0, blob, raw.Length);
            Array.Clear(raw, 0, raw.Length);
            var c = new CREDENTIAL { Type = 1, TargetName = target, UserName = user, Persist = persist,
                CredentialBlobSize = (uint)(passwordChars * 2), CredentialBlob = blob };
            if (!CredWriteW(ref c, 0)) throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        }
        finally { Marshal.FreeHGlobal(blob); }
    }

    public static bool Delete(string target)
    {
        if (CredDeleteW(target, 1, 0)) return true;
        var err = Marshal.GetLastWin32Error();
        if (err == 1168) return false; // not found
        throw new System.ComponentModel.Win32Exception(err);
    }

    public static List<string[]> List(string filter)
    {
        var result = new List<string[]>();
        int count; IntPtr buffer;
        if (!CredEnumerateW(filter, 0, out count, out buffer))
        {
            var err = Marshal.GetLastWin32Error();
            if (err == 1168) return result;
            throw new System.ComponentModel.Win32Exception(err);
        }
        try
        {
            for (int i = 0; i < count; i++)
            {
                var p = Marshal.ReadIntPtr(buffer, i * IntPtr.Size);
                var c = (CREDENTIAL)Marshal.PtrToStructure(p, typeof(CREDENTIAL));
                result.Add(new[] { c.TargetName, c.UserName ?? "", c.Persist == 3 ? "Enterprise" : c.Persist == 2 ? "LocalMachine" : "Session" });
            }
        }
        finally { CredFree(buffer); }
        return result;
    }
}
'@

function Get-Target {
    if (-not $Kind) { throw 'Give -Kind (FTP, SMTP, PdfOwner, PdfUser, Certificate or TimeServer).' }
    if ($ProfileName) { "ButeoPDF/$Kind/$ProfileName" } else { "ButeoPDF/$Kind" }
}

switch ($Action) {
    'List' {
        # only names and users are shown, never a password
        $rows = [ButeoCred]::List('ButeoPDF/*')
        if (-not $rows.Count) { Write-Host 'No ButeoPDF credentials for this user.'; break }
        $rows | ForEach-Object { [pscustomobject]@{ Target = $_[0]; UserName = $_[1]; Persist = $_[2] } } | Format-Table -AutoSize
    }
    'Remove' {
        $target = Get-Target
        if ($PSCmdlet.ShouldProcess($target, 'remove the credential')) {
            if ([ButeoCred]::Delete($target)) { Write-Host "Removed: $target" } else { Write-Warning "Not found: $target" }
        }
    }
    'Set' {
        $target = Get-Target
        if (-not $Password) { $Password = Read-Host -AsSecureString "Password for $target" }
        if ($Password.Length -eq 0) { throw 'The password is empty.' }
        if ($PSCmdlet.ShouldProcess($target, 'store the credential')) {
            $ptr = [Runtime.InteropServices.Marshal]::SecureStringToGlobalAllocUnicode($Password)
            try { [ButeoCred]::Write($target, $UserName, $ptr, $Password.Length, $(if ($Persist -eq 'Enterprise') { 3 } else { 2 })) }
            finally { [Runtime.InteropServices.Marshal]::ZeroFreeGlobalAllocUnicode($ptr) }
            Write-Host "Stored: $target ($Persist)"
        }
    }
}
