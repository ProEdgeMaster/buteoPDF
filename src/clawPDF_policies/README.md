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
- Not configured = the user decides. Policies only ever restrict; nothing is written to the policy keys.
- The application logs `Group Policy is active for: ...` (Info level) listing the configured policy names.

| Policy value | Type | Meaning |
|---|---|---|
| `Language`, `OcrLanguage`, `OutputFolder` | string | text; `OutputFolder` expands `%VARIABLES%` |
| `Theme` | string | `System`, `Light`, `Dark` |
| `LoggingLevel` | string | `Off`, `Fatal`, `Error`, `Warn`, `Info`, `Debug`, `Trace` |
| `OutputFormat` | string | `Pdf`, `PdfA1B`, `PdfA2B`, `PdfA3B`, `PdfX`, `PdfOCR24`, `Jpeg`, `Png`, `Tif` |
| `AskSwitchDefaultPrinter`, `PrinterDialogTopMost` | DWORD | 1 = yes, 0 = no |
| `DisableScripting`, `DisableCustomGhostscriptParameters`, `DisableFtp`, `DisableSmtp`, `DisableEmailClient`, `LockProfileManagement`, `RequireSecureFtp`, `DisableCredentialManager`, `DisableOpenViewer` | DWORD | 1 = restrict |

Invalid values (unknown format, text in a DWORD, empty text) are ignored and logged as a warning.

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
