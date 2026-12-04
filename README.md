# ButeoPDF - Virtual PDF/OCR/Image (Network) Printer

ButeoPDF is a fork of [clawPDF](https://github.com/clawsoftware/clawPDF), the open-source virtual PDF/OCR/Image printer. It creates documents in many formats (PDF, PDF/A-1b, PDF/A-2b, PDF/A-3b, PDF/X, PDF/Image, OCR, SVG, PNG, JPEG, TIF and TXT), lets you edit or remove metadata, and protects PDFs with a password and up to 256-bit AES encryption.

It has a scripting interface to automate and integrate it into your applications, and it can be installed on a print server to print over the network.

Version 0.9.4 modernises the platform (64-bit, .NET Framework 4.8.1, Ghostscript 10.08.0, iText 9), redesigns the windows with a Fluent look, and adds what an organisation needs to manage it: Group Policy templates, encrypted FTP, passwords kept out of exported settings, and a resident tray mode.

# Download

Installers are published on the [releases page](https://github.com/ProEdgeMaster/buteoPDF/releases). You can also build the MSI yourself (see [Build](#build)).

The installer is per machine, 64-bit only (`ButeoPDF_<version>_setup_x64.msi`). The binaries are **not code-signed**.

# Features

- Print to PDF, PDF/A-1b, PDF/A-2b, PDF/A-3b, PDF/X, PDF/Image, OCR, SVG, PNG, JPEG, TIF and TXT
- Print valid [PDF/A-1b](docs/pdfa_valid/PDFA-1b.pdf), [PDF/A-2b](docs/pdfa_valid/PDFA-2b.pdf) and [PDF/A-3b](docs/pdfa_valid/PDFA-3b.pdf)
- [Optical Character Recognition (OCR)](https://github.com/clawsoftware/clawPDF/wiki/Optical-Character-Recognition-(OCR)) with Portuguese, English, German, French and Spanish data (default `por+eng`)
- [Scripting Interface (Python, Powershell, VBScript...)](https://github.com/clawsoftware/clawPDF/wiki/Scripting-Interface)
- [Shared Network Printing](https://github.com/clawsoftware/clawPDF/wiki/Install-as-Network-Printer)
- [SVG Export](https://github.com/clawsoftware/clawPDF/wiki/SVG-Export)
- [Drag and Drop Support](https://github.com/clawsoftware/clawPDF/wiki/Drag-and-Drop)
- [Merge Files](https://github.com/clawsoftware/clawPDF/wiki/Merge-Files)
- [Command Line Support](#command-line) and [Silent Printing](https://github.com/clawsoftware/clawPDF/wiki/Silent-Printing)
- [Custom Paper Sizes / Standard Paper Sizes](https://github.com/clawsoftware/clawPDF/wiki/(Custom)-Paper-Sizes)
- Digital signatures with time stamps (RFC 3161), 256-bit AES encryption
- Upload by **FTPS** (explicit or implicit TLS) or SMTP, open the e-mail client, run a script, print
- Fluent (Windows 11 style) windows, light/dark theme, designed with WCAG 2.2 AA contrast and screen-reader names in mind
- Full Unicode support, 25 translations including European Portuguese (pt-PT)
- Multiple profiles, additional printers with an assigned profile
- Resident **tray mode** with a named-pipe fast path, so print jobs open without a cold start
- Easy to deploy: MSI, exported configuration, [Group Policy](#group-policy-and-deployment)
- No adware, spyware and nagware

The links to the wiki point to the upstream clawPDF documentation, which still describes these features.

# Demo

The animations were recorded with clawPDF 0.9.x; the windows of ButeoPDF 0.9.4 have been redesigned.

## Optical Character Recognition (OCR)

![OCR](docs/images/ImageOCR.gif?raw=true "OCR")

## [Scripting Interface](docs/com_examples/Powershell/CreatePDFwithPassword.ps1)

![ScriptingInterface](docs/images/ScriptingInterface.gif?raw=true "Scripting Interface")

## Print a PDF and protect it with a password

![PrintPDFwithPassword](docs/images/PrintPDFwithPassword.gif?raw=true "PrintPDFwithPassword")

## Merge multiple documents

![Merge](docs/images/MergeFiles.gif?raw=true "Merge")

# Requirements

- Windows 10 or Windows 11, **64-bit** (x86 and ARM64 are not built any more)
- [.NET Framework 4.8.1](https://dotnet.microsoft.com/download/dotnet-framework)
- [Visual C++ Redistributable 14 (x64)](https://aka.ms/vs/17/release/vc_redist.x64.exe)

The installer checks both and tells you what is missing.

## Known limitations

- Windows Protected Print Mode (Windows 11) blocks third-party port monitors and V3 print drivers, so the ButeoPDF printer is expected not to work while it is switched on.
- Older Windows versions (7, 8) are not supported by .NET Framework 4.8.1.

# Command Line

## Resident tray mode
```
ButeoPDF.exe /Background
```
Keeps ButeoPDF in the system tray with the pipe server running. The installer registers this for all users (`HKLM\...\Run`). Opening the application again (shortcut, tray icon) brings the window back; closing the window with X leaves ButeoPDF in the tray. Use *Exit* in the tray menu to quit.

## Batch Printing
```
The GUID for the Profile parameter is located under: HKEY_CURRENT_USER\Software\buteoPDF\Settings\ConversionProfiles\[id]\Guid

ButeoPDF.exe /PrintFile=D:\example.docx /profile=f81ea998-3a76-4104-a574-9a66d6f3039b
ButeoPDF.exe /PrintFile=D:\example.pdf /profile=JpegGuid
ButeoPDF.exe /PrintFile=D:\example.pdf /profile=JpegGuid /OutputPath=D:\batchjob

ButeoPDF.exe /PrintFile=D:\example.txt /printerName=ButeoPDF2
ButeoPDF.exe /PrintFile=D:\example.docx /printerName=ButeoJPG
```

## Overwrite Config
```
- To deploy a default configuration in an enterprise environment.
- To export a configuration select "Application Settings -> Debug -> Save settings to file".
  The exported file contains NO passwords (see below).

ButeoPDF.exe /Config=D:\ButeoPDF.ini
```

## Printer Management
```
SetupHelper.exe /Printer=Add /Name=ExamplePrinter
SetupHelper.exe /Printer=Remove /Name=ExamplePrinter
```

## ManagePrintJobs
```
ButeoPDF.exe /ManagePrintJobs
```

# Group Policy and deployment

The templates are in [`src/clawPDF_policies`](src/clawPDF_policies) (`ButeoPDF.admx` with `en-US` and `pt-PT` language files). Install them in the domain Central Store with `Install-Policies.ps1 -CentralStore`, then see *Administrative Templates > ButeoPDF*, for computer and user configuration (the computer policy wins). The application reads the policies at start, when saving and before every conversion, and disables the managed controls in its windows.

| Area | Policies |
|---|---|
| Application | interface language, theme, logging level, ask before changing the default printer, keep the print dialog on top |
| Security | disable post-conversion scripts, custom Ghostscript parameters, FTP, SMTP and the e-mail client; require an encrypted FTP connection (FTPS); do not use the Windows Credential Manager; prevent adding, renaming and deleting profiles |
| Output | mandatory output folder, mandatory output format, OCR language, do not open the viewer after conversion |

`Test-Policies.ps1` checks that the templates and the application agree. The [policy README](src/clawPDF_policies/README.md) lists every registry value.

## Passwords

- **Exported settings contain no passwords.** Where a password is needed, ButeoPDF asks for it when a document is converted (this includes the login of a secured time server). After importing, ButeoPDF lists the profiles that cannot ask (automatic saving) and the certificate files that are missing on that computer.
- Profiles with automatic saving read the password from the **Windows Credential Manager** of the current user: `ButeoPDF/<Kind>/<profile name>` or `ButeoPDF/<Kind>`, with Kind = `FTP`, `SMTP`, `PdfOwner`, `PdfUser`, `Certificate` or `TimeServer`. `Manage-ButeoCredential.ps1` creates, lists and removes them.
- Passwords saved in a profile are protected with DPAPI for the current user. Passwords saved by older versions (fixed-key encryption) are not read any more and must be entered again.
- Passwords are never taken from Group Policy: policy values can be read by every user of the domain.

## FTP

FTP uses FluentFTP. New profiles use explicit TLS (FTPS): TLS 1.2 or later, encrypted data channel, validated server certificate, and no fallback to plain FTP. A server with an internal or self-signed certificate can be trusted by entering its certificate thumbprint in the profile. Plain FTP remains available for old profiles (with a warning) unless the policy *Require an encrypted FTP connection* is enabled.

# Changelog

## v0.9.5 (in development)

- [email] SMTP rewritten with MailKit 5: STARTTLS and implicit TLS, timeouts, clearer errors; the body is no longer written to the log
- [email] Windows sign-in for SMTP (Kerberos through SSPI, optional NTLM, fallback to user name and password) for an on-premises Exchange server; no password needed
- [enterprise] Group Policy *Configure e-mail sending (SMTP)* (defaults or enforced) and *Require an encrypted SMTP connection*; the SMTP settings window shows what is managed and has *Test connection*
- [email] `<UserEmail>`, `<UserUPN>` and `<UserDisplayName>` (from Active Directory) for sender and recipients
- [email] New action *Open in Outlook*: opens an unsent e-mail in Outlook (classic) with the documents attached, the Outlook signature and optional recipients; the user only adds the recipient and sends. Falls back to the default MAPI client; warns about large attachments (limit by profile or Group Policy); can send from a chosen account or shared mailbox and keep a copy of the documents; the e-mail button of the print dialog uses it when Outlook is installed. The *Open e-mail client* action also accepts the Active Directory tokens

## v0.9.4

- [platform] 64-bit only, .NET Framework 4.8.1, Ghostscript 10.08.0, iText 9.8.1.1, NLog 6.2.2; renamed to ButeoPDF
- [ui] Windows redesigned with WPF UI (Fluent), contrast and accessibility review, new progress dialog, European Portuguese translation
- [ocr] Portuguese OCR data added; `por+eng` is the default OCR language
- [enterprise] Group Policy templates (en-US, pt-PT), Windows Credential Manager for passwords, settings exported without passwords, time server login asked during the job
- [ftp] FTP rewritten with FluentFTP: FTPS with certificate validation
- [security] Ghostscript always runs with `-dSAFER`; named pipe and mutexes limited to the current user and SYSTEM; passwords stored with DPAPI instead of a fixed key
- [tray] Resident tray mode (`/Background`); opening the application again returns to the same instance, closing the window keeps it in the tray
- [bugfix] Saving no longer fails with "file in use" when another process briefly holds the output file (shared access and retry); a page with a background is no longer drawn twice; unexpected signing errors no longer produce a damaged file; a changed logging level takes effect without a restart
- [installer] New WiX MSI (64-bit), file list generated from the build output

For older versions see the [upstream changelog](https://github.com/clawsoftware/clawPDF/wiki/Changelog).

# Build

Requirements: Visual Studio or Build Tools with the **.NET desktop** and **Desktop development with C++** workloads (this repository is built with the Visual Studio Build Tools 2026 toolset). The strong-name key (`.pfx`) is not in the repository.

```
MSBuild clawPDF.sln -p:Configuration=Release -p:Platform=x64 -p:SignAssembly=false -p:DelaySign=false -restore
```

The output is in `src\_Build\Release`.

## MSI

```
dotnet tool install --global wix --version 5.0.2
wix extension add -g WixToolset.UI.wixext/5.0.2
powershell -File src\clawPDF_setup_wix\Build-Msi.ps1
```

The file list (`Files.wxs`) is generated from the build output by `Update-WixFiles.ps1`; the MSI is written to `src\_MSI`. The older Visual Studio installer project (`src\clawPDF_setup`) is not maintained.

The Ghostscript DLLs and the OCR data are regular files in the repository (the repository is a GitHub fork, which cannot store new Git LFS objects); see [`src/lib/THIRD_PARTY_BINARIES.md`](src/lib/THIRD_PARTY_BINARIES.md) for their origin and checksums.

# Third-party

## ButeoPDF uses the following licensed software or parts of the source code:

- clawPDF (https://github.com/clawsoftware/clawPDF), licensed under AGPL v3 license.
- PDFCreator (https://github.com/pdfforge/PDFCreator), licensed under AGPL v3 license.
- Pdftosvg.net (https://github.com/dmester/pdftosvg.net), licensed under MIT license.
- iText (https://github.com/itext/itext-dotnet), licensed under AGPL v3 license.
- NLog (https://github.com/NLog/NLog), licensed under BSD 3-Clause.
- FluentFTP (https://github.com/robinrodricks/FluentFTP), licensed under MIT license.
- WPF UI (https://github.com/lepoco/wpfui), licensed under MIT license.
- PdfScribe (https://github.com/stchan/PdfScribe), licensed under AGPL v3 license.
- clawmon (src/clawmon), licensed under GPL v2 license.
- Microsoft Postscript Printer Driver (https://docs.microsoft.com/en-us/windows-hardware/drivers/print/microsoft-postscript-printer-driver), copyright (c) Microsoft Corporation. All rights reserved.
- Ghostscript (https://www.ghostscript.com/download/gsdnld.html), licensed under AGPL v3 license.
- Tesseract language data, tessdata_best (https://github.com/tesseract-ocr/tessdata_best), licensed under Apache 2.0.
- SystemWrapper (https://github.com/jozefizso/SystemWrapper), licensed under Microsoft Public license.
- DataStorage and DynamicTranslator: the pdfforge binaries were replaced by source files in this repository.
- Appbar_save (http://modernuiicons.com/), licensed under Attribution-NoDerivs 3.0 Unported.
- Appbar_cogs (http://modernuiicons.com/), licensed under Attribution-NoDerivs 3.0 Unported.
- Appbar_page_file_pdf (http://modernuiicons.com/), licensed under Attribution-NoDerivs 3.0 Unported.


# License

ButeoPDF is licensed under AGPL v3 license<br>
Copyright (C) 2026 F.Figueiredo (ProEdgeMaster), based on clawPDF, Copyright (C) 2023 // Andrew Hess // clawSoft
