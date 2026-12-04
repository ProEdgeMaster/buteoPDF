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
| `DisableScripting`, `DisableCustomGhostscriptParameters`, `DisableFtp`, `DisableSmtp`, `DisableEmailClient`, `LockProfileManagement`, `RequireSecureFtp`, `DisableOpenViewer` | DWORD | 1 = restrict |

Invalid values (unknown format, text in a DWORD, empty text) are ignored and logged as a warning.

## Changing a policy / Alterar uma política

`PolicyNames.cs` (application) and `ButeoPDF.admx` / `*.adml` must stay in step: run `Test-Policies.ps1`.
