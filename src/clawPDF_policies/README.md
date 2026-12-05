# ButeoPDF Group Policy templates / Modelos de Política de Grupo

Languages / Idiomas: `en-US`, `pt-PT`. Policy location / Localização: **Administrative Templates > ButeoPDF**
(Computer Configuration and User Configuration / Configuração do Computador e do Utilizador).

## Deploy / Implementação

```powershell
.\Test-Policies.ps1                  # consistency check (ADMX, both ADML, application)
.\Install-Policies.ps1 -CentralStore # domain Central Store (needs rights on SYSVOL)
.\Install-Policies.ps1 -Local        # gpedit.msc on one computer (administrator)
```

Use `-WhatIf` to preview. Existing files are backed up as `*.bak`.

## How the application applies them / Como a aplicação aplica

- Registry key: `HKLM\SOFTWARE\Policies\ButeoPDF` and `HKCU\SOFTWARE\Policies\ButeoPDF`.
  The **computer policy wins** over the user policy. Standard users cannot write to these keys.
- Policies are read when the application starts, when settings are saved and again **before every conversion**
  (so profiles coming from the print dialog, COM or the command line are covered too).
- A configured policy disables its control in the settings windows (with an explanation for screen readers).
  Features switched off are removed from the profile "Actions" list.
- Not configured = the user decides. Nothing is ever written to the policy keys. The SMTP settings are the exception to "a policy always wins": see below.
- The application logs `Group Policy is active for: ...` (Info level) listing the configured policy names.

| Policy value | Type | Meaning |
|---|---|---|
| `Language`, `OcrLanguage`, `OutputFolder` | string | text; `OutputFolder` expands `%VARIABLES%` |
| `Theme` | string | `System`, `Light`, `Dark` |
| `LoggingLevel` | string | `Off`, `Fatal`, `Error`, `Warn`, `Info`, `Debug`, `Trace` |
| `OutputFormat` | string | `Pdf`, `PdfA1B`, `PdfA2B`, `PdfA3B`, `PdfX`, `PdfOCR8`, `PdfOCR24`, `PdfOCR32`, `Jpeg`, `Png`, `Tif` |
| `AskSwitchDefaultPrinter`, `PrinterDialogTopMost` | DWORD | 1 = yes, 0 = no |
| `DisableScripting`, `DisableCustomGhostscriptParameters`, `DisableFtp`, `DisableSmtp`, `DisableEmailClient`, `LockProfileManagement`, `RequireSecureFtp`, `RequireSecureSmtp`, `DisableCredentialManager`, `DisableOpenViewer` | DWORD | 1 = restrict |
| `SmtpServer`, `SmtpSender` | string | SMTP host (or alias); sender, e.g. `<UserEmail>` |
| `SmtpPort` | DWORD | 1-65535 |
| `SmtpSecurity` | string | `StartTls`, `ImplicitTls`, `None` |
| `SmtpAuthMode` | string | `Integrated`, `Password`, `Anonymous` |
| `SmtpAllowNtlm`, `SmtpFallbackToPassword`, `SmtpEnforce` | DWORD | 1 = yes, 0 = no |
| `RequireAuditTrail`, `RequireSecureSyslog`, `AccessibleDocument` | DWORD | 1 = yes, 0 = no. `RequireAuditTrail` forces the audit trail and the Event Log record on in every profile; `RequireSecureSyslog` forces TLS |
| `AuditFolder`, `DocumentLanguage`, `SyslogServerThumbprint` | string | audit folder (expands `%VARIABLES%`); document language, e.g. `pt-PT`; thumbprint of the syslog server certificate |
| `SyslogHost` | string | syslog server; setting it switches the syslog on in every profile and replaces its values (`SyslogPort`, `SyslogFormat`, `SyslogFraming`, `SyslogServerThumbprint`) |
| `SyslogPort` | DWORD | 1-65535 (6514 = TLS) |
| `SyslogFormat` | string | `json`, `cef` |
| `SyslogFraming` | string | `octet` (RFC 5425), `newline` |
| `SpoolRetentionDays` | DWORD | days after which an unfinished print job in the spool folder of the user is removed (0 = never, default 7) |
| `OcrResolution` | DWORD | dpi 100-1200, 0 = automatic |
| `OutlookAttachmentWarningMb` | DWORD | size in MB above which *Open in Outlook* asks for confirmation (0 = never) |

Invalid values (unknown format, text in a DWORD, empty text) are ignored and logged as a warning.

## E-mail over SMTP with Windows sign-in / E-mail por SMTP com início de sessão do Windows

Policy **Configure e-mail sending (SMTP)** (*Administrative Templates > ButeoPDF > E-mail (SMTP)*) gives every
workstation the organization's mail server. Typical setup for an **on-premises Exchange** server:

| Value | Example |
|---|---|
| Server | `smtp.contoso.com` (DNS alias or the FQDN of the Exchange/relay server) |
| Port / security | `587` / STARTTLS |
| Sign-in | Windows sign-in (Kerberos): the signed-in user's ticket is used, **no password** |
| Sender | `<UserEmail>` (the `mail` attribute of the user in Active Directory; also `<UserUPN>`, `<UserDisplayName>`) |

- **Defaults or enforced.** Without *Enforce* the values are only defaults for profiles that have no SMTP server yet;
  users can change them. With *Enforce* they always replace the profile values and the fields are locked in the settings
  window. When the policy is enabled **all** its values are written, also the ones left at their default.
- **Fallback chain** (sign-in "Windows sign-in"): Kerberos, then NTLM only if *Allow NTLM* is set (off by default),
  then user name and password if *Use user name and password...* is set and a password exists (profile or
  Credential Manager `ButeoPDF/SMTP[/profile]`). Passwords are never read from policy.
- **Exchange side.** A Receive Connector that offers *Integrated Windows authentication* (`AUTH GSSAPI`) with TLS,
  reachable from the workstations. The service principal name `SMTP/<name used above>` (or `SmtpSvc/<name>`) must be
  registered; for a DNS alias in front of several servers use an Alternate Service Account. The sender must be allowed
  to send as the signed-in user (default for their own mailbox).
- **Outside the network** (no domain controller reachable, no VPN) Kerberos fails: keep the password fallback or use
  an authenticated relay.
- `DisableEmailClient` also removes the *Open in Outlook* action.
- *Open in Outlook*: the print dialog's e-mail button uses it when Outlook (classic) is installed (otherwise the MAPI client). *Send from* picks an Outlook account, or sends on behalf of a shared mailbox (needs the *Send on Behalf* permission). *Keep a copy* stores the documents in a folder before Outlook opens.
- *Test connection* in the SMTP action of the settings window shows which sign-in method worked.

## Changing a policy / Alterar uma política

`PolicyNames.cs` (application) and `ButeoPDF.admx` / `*.adml` must stay in step: run `Test-Policies.ps1`.

## Passwords for deployments / Palavras-passe em implantações

Exported `.ini` files carry **no passwords**. A person is asked for them when a document is converted, but a profile
with automatic saving cannot ask. It reads the password from the **Windows Credential Manager** of the current user:

| Target | Used for |
|---|---|
| `ButeoPDF/<Kind>/<profile name>` | only that profile |
| `ButeoPDF/<Kind>` | every profile (tried second) |

`<Kind>`: `FTP`, `SMTP`, `PdfOwner`, `PdfUser`, `Certificate` (password of the signature certificate), `TimeServer`
(the credential's user name is the time server login). A password saved in the profile always wins.

```powershell
.\Manage-ButeoCredential.ps1 -Kind FTP -ProfileName "Contabilidade"   # asks for the password (secure prompt)
.\Manage-ButeoCredential.ps1 -Action List
.\Manage-ButeoCredential.ps1 -Action Remove -Kind FTP -ProfileName "Contabilidade"
```

- Credentials belong to **one user** (DPAPI of that user): run the script as the user who converts, e.g. from a logon
  script or an Intune remediation that gets the secret from a protected source (vault).
- **Never put passwords in Group Policy** (or in scripts on shares): policy values can be read by every user of the
  domain. For the same reason this version has no policy that carries a password.
- The policy `DisableCredentialManager` switches the lookup off.
- Where possible avoid shared passwords altogether: certificates in the Windows store, Kerberos/integrated sign-in.
