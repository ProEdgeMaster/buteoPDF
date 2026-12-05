# ButeoPDF - Virtual PDF/OCR/Image (Network) Printer

ButeoPDF is a fork of [clawPDF](https://github.com/clawsoftware/clawPDF), the open-source virtual PDF/OCR/Image printer. It creates documents in many formats (PDF, PDF/A-1b, PDF/A-2b, PDF/A-3b, PDF/X, PDF/Image, OCR, SVG, PNG, JPEG, TIF and TXT), lets you edit or remove metadata, and protects PDFs with a password and up to 256-bit AES encryption.

It has a scripting interface to automate and integrate it into your applications, and it can be installed on a print server to print over the network.

Version 0.9.6 adds what a municipality needs to keep records: configurable OCR resolution, record metadata (ISO 15489 / ISO 23081), a tamper-evident audit trail that can be sent to a SIEM over syslog (TLS), XMP metadata, an accessibility foundation, an installer that prepares the audit folders, and the matching Group Policy settings.

Version 0.9.4 modernises the platform (64-bit, .NET Framework 4.8.1, Ghostscript 10.08.0, iText 9), redesigns the windows with a Fluent look, and adds what an organisation needs to manage it: Group Policy templates, encrypted FTP, passwords kept out of exported settings, and a resident tray mode.

# Download

Installers are published on the [releases page](https://github.com/ProEdgeMaster/buteoPDF/releases). You can also build the MSI yourself (see [Build](#build)).

The installer is per machine, 64-bit only (`ButeoPDF_<version>_setup_x64.msi`). The binaries are **not code-signed**.

# Features

- Print to PDF, PDF/A-1b, PDF/A-2b, PDF/A-3b, PDF/X, PDF/Image, OCR, SVG, PNG, JPEG, TIF and TXT
- Print valid [PDF/A-1b](docs/pdfa_valid/PDFA-1b.pdf), [PDF/A-2b](docs/pdfa_valid/PDFA-2b.pdf) and [PDF/A-3b](docs/pdfa_valid/PDFA-3b.pdf)
- [Optical Character Recognition (OCR)](https://github.com/clawsoftware/clawPDF/wiki/Optical-Character-Recognition-(OCR)) with Portuguese, English, German, French and Spanish data (default `por`)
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

OCR settings are per profile (*OCR* tab, and the *OCR* tab of the print dialog):

- **Language(s):** Tesseract language codes without the `.traineddata` extension. The default is `por`. With `por+eng` the first language is the main one and the second is only tried on words the first reads with low confidence, so add English only for documents that really contain English terms.
- **Resolution (dpi):** the resolution at which the pages are rendered before text recognition. **Auto** (default) measures the resolution of the scanned pages in the print job (median of the page-sized images, limited to 200 to 400 dpi), so a 400 dpi scan is not reduced and a 200 dpi scan is not enlarged; if nothing can be measured it uses 300 dpi. Choose 200, 300, 400, 600 or any value from 100 to 1200 to force it. The measurement is written to the log (*OCR resolution measured from the job*).
- The **PDF/OCR Gray (text documents)** profile prints in gray scale, which is smaller and faster than RGB for text in black on white. It is created with new settings; existing installations can create the profile by copying *PDF/OCR (overlay with text)* and choosing the format *PDF/Gray-OCR*.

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

## Record metadata and audit trail (SIEM)

Enable *Record metadata and audit trail* in the *Document* tab of a profile. Then:

- The print dialog asks for **document type, reference, department, classification code and access level** (the *Metadata* tab). A field marked *required* with no value and no default stops the conversion and is entered in the audit trail.
- Next to every output a **metadata file** `<name>.metadata.json` is written: identity, description, use, SHA-256 of the files, event history (capture, text recognition) and a Dublin Core summary. The layout is ButeoPDF's own, meant to be mapped to the metadata of a records system (for example MoReq2010 / ISO 16175); it is not the MoReq2010 export format.
- The **audit trail** gets one event per output file (conversion) and one per delivery (FTP, e-mail, printer, script), in `audit-YYYY-MM.jsonl` in the audit folder of the profile (default: `%ProgramData%\ButeoPDF\Audit` when the installer created it, otherwise `%LOCALAPPDATA%\ButeoPDF\Audit`; use a central folder or a share for the SIEM agent). Each line is JSON with Elastic Common Schema field names: `@timestamp` (UTC), `event.action`, `event.outcome`, `event.reason`, `user.name`, `user.domain`, `user.id` (SID), `host.name`, `file.name`, `file.hash.sha256`, `buteopdf.profile`, `buteopdf.destination.type` and `.address`, `buteopdf.record_id`, `buteopdf.reference`. No document content and no passwords are written, and e-mail recipients are reduced to their domains.
- Every line holds the hash of the previous one, so a changed, removed or inserted line is detected. This makes the trail **tamper evident, not tamper proof**: give users permission to add to the folder but not to change or delete files, and forward the events to the SIEM.
- The events are also written to the **Windows Event Log** (log *Application*, source `ButeoPDF`; ids 1000 conversion succeeded, 1001 failed, 1100 delivery succeeded, 1101 failed), which SIEM agents collect. The installer registers the source (with the message file of the .NET Framework, so that the text of the event shows as it is) and removes it on uninstall. Without it the events still reach the SIEM through the files.
- **Permissions of the audit folder.** The installer creates `%ProgramData%\ButeoPDF\Audit` so that users can create and read the audit files and **add** to them, but cannot overwrite, truncate, rename or delete them or change their permissions (the owner of a file has no implicit right to change them); administrators and the system have full control. The events waiting to be sent by syslog are kept per user in `%LocalAppData%\ButeoPDF\Queue`, so that one user cannot add to or change the events another user has still to send. The uninstaller never removes the audit folder. A local administrator can still change the files: the copy in the SIEM is the real protection.
- `tools\Export-ButeoAudit.ps1 -Path <folder or file> -Format Json|Csv|Cef [-OutFile ...]` checks the hash chain and exports the events (CEF for ArcSight, Sentinel, Splunk and similar).

- **Syslog.** Tick *Send the events to a syslog collector (SIEM)* to send every event as an RFC 5424 message (facility 13 *log audit*; severity 6, or 4 for failures; `MSGID` is the event action) framed by octet counting over **TLS (RFC 5425, port 6514)**. The message is the JSON event (ECS field names) or CEF. The framing is octet counting by default (RFC 5425); choose *One message per line* for collectors that do not read octet counting. The collector certificate is validated against the Windows trust store, or pinned with its thumbprint (for a private or self-signed certificate); a client certificate (thumbprint, from the Windows certificate store) enables mutual TLS. Without TLS the events travel in clear text; use that only for a collector on the same computer. Sending never delays or fails a conversion: every message is first written to a queue file (`syslog-outbox.queue` in the audit folder) and sent with 3 second time-outs; what cannot be sent stays in the queue and goes out with the next event (at most 5000 messages are kept, the audit files always hold every event). Delivery is at least once, so the SIEM should deduplicate on `event.id`. Because the queue is only sent when a conversion happens, a computer that is switched off or idle does not send late events by itself.
- **Checkpoints.** Before the first event of every day and of every new monthly file, a `checkpoint` event is written with the hash of the last line before it (`buteopdf.checkpoint.head`; for a new file, the last line of the previous file). Once the SIEM has the checkpoint, deleting or rewriting the file on the computer no longer goes unnoticed, and the chains of consecutive files are linked. Every event carries `buteopdf.schema_version` (now `1.0`), `event.name` (`buteopdf.<action>`) and `event.dataset` (`buteopdf.audit`).
- **XMP metadata.** The record information is also written to the XMP metadata of the PDF (setting *Also write the record information to the XMP metadata of the PDF*), without changing anything that is already there (title, author, dates and the PDF/A identification stay as the converter wrote them): `dc:identifier` (`urn:uuid:` and the record id), `dc:type` (document type), `dc:language` (the language of the document, when known) and `dc:rights` (access level). These Dublin Core properties belong to the schemas that PDF/A predefines. Reference, department, classification and the text recognition (language and resolution actually used) go in the `buteopdf:` properties (`http://ns.buteopdf.org/record/1.0/`), which in a PDF/A file have to be declared in an extension schema; that is only done when *In PDF/A files also write reference, department, classification and text recognition* is ticked, which is **off by default** and should be turned on only after the files pass a PDF/A validator (`tools\Validate-PdfA.ps1`, which uses veraPDF). PDF/A-1 files are not changed. After writing, the file is read back and checked (XMP readable and not compressed, same page count, title, author and PDF/A identification unchanged, record id present); if anything fails the file stays as it was and a warning is logged. This step has not been validated with veraPDF yet.

What this does not do: the time comes from the computer clock (keep it synchronised with NTP or the domain, ISO/IEC 27001:2022 A.8.17), retention and access control of the audit folder are the administrator's job, and the changes to profiles and settings are not audited yet. The feature supports the logging, monitoring and evidence controls of ISO/IEC 27001:2022 (for example A.5.28, A.8.15, A.8.16) and the logging measures of the Portuguese cybersecurity regime (Decreto-Lei n.º 125/2025, which transposes the NIS 2 Directive; confirm the scope and the obligations of your entity with the CNCS and your DPO), but it is not a certification or a statement of compliance.

## Accessibility of the documents

The *Accessibility* option (PDF settings) writes the language of the document and asks the viewer to show its title instead of the file name. Both help screen readers and meet WCAG 2.2 techniques PDF16 and PDF18. It does **not** make a PDF conform to PDF/UA (ISO 14289): a document printed to a virtual printer has no structure (tags), reading order or alternative text, and OCR only adds a hidden text layer. Documents that must be fully accessible need to be authored with structure in the source application or tagged afterwards. Leave the language empty when unsure, because a wrong language makes screen readers mispronounce the text.

## FTP

FTP uses FluentFTP. New profiles use explicit TLS (FTPS): TLS 1.2 or later, encrypted data channel, validated server certificate, and no fallback to plain FTP. A server with an internal or self-signed certificate can be trusted by entering its certificate thumbprint in the profile. Plain FTP remains available for old profiles (with a warning) unless the policy *Require an encrypted FTP connection* is enabled.

# Changelog

## v0.9.6

- [policies] New Group Policy settings: require the audit trail, audit folder, syslog server (host, port, format, framing, certificate thumbprint), require TLS for syslog, OCR resolution, accessible documents, and the grey and CMYK OCR formats in the output format
- [security] The print monitor (runs inside the Windows spooler as SYSTEM) now creates the spool folder, the spool file and the control file as the user who printed, and refuses a local job whose user it cannot identify, so a junction or symbolic link in the profile of the user can no longer redirect a SYSTEM write; the user lookup also handles more than 128 processes
- [security] The print monitor tells `ButeoPDF.Bridge` (SYSTEM) the SID of the user and whether the job is local on its own command line; the Bridge no longer takes the identity or the kind of job from the `.inf` (in a folder the user can write), finds the session by SID, and refuses a control file that is a link or was not created by the job user (local) or by SYSTEM/administrators and writable by others (network)
- [security] Print jobs that come from the network are spooled in `%ProgramData%\ButeoPDF\Spool\user_<name>` (only SYSTEM and administrators can write there; the installer creates the folders) instead of the TEMP folder of SYSTEM, and a local job whose profile folder is not available is refused
- [security] Unfinished print jobs no longer stay for ever: the print monitor removes what is older than a day from `%ProgramData%\ButeoPDF\Spool`, the application removes the jobs left in the spool folder of the user after 7 days (policy *Remove unfinished print jobs after a number of days*, 0 = never), the uninstaller empties the spool folder, and every removal is written to the log and to the Windows Event Log (event 1200)
- [security] The syslog queue is kept per user in `%LocalAppData%\ButeoPDF\Queue` (no shared folder)
- [installer] The MSI registers the Windows Event Log source `ButeoPDF` and creates the audit folders in ProgramData with append-only permissions for users. The MSI of the GitHub release is not code-signed
- [ocr] Configurable OCR resolution, with an automatic mode (default) that measures the scanned pages of the job and keeps it between 200 and 400 dpi; 300 dpi when it cannot be measured (previously fixed at 200 dpi)
- [ocr] `por` is now the default OCR language (was `por+eng`); existing profiles keep their language
- [ocr] New profile *PDF/OCR Gray (text documents)*
- [records] New *Record metadata and audit trail* option per profile: five record fields (document type, reference, department, classification code, access level) with defaults and *required* flags, asked in the print dialog; a metadata file (`<name>.metadata.json`, ISO 23081 groups plus Dublin Core) next to every output; and an audit trail for the SIEM (monthly JSON lines with a hash chain and daily checkpoints, optional Windows Event Log, optional syslog over TLS in JSON or CEF), with `tools/Export-ButeoAudit.ps1` to verify and export (JSON, CSV, CEF)
- [accessibility] New *Accessibility* option in the PDF settings: writes the document language (`/Lang`) and asks the viewer to show the title (`/DisplayDocTitle`), which screen readers need. The language is taken from the profile, or from the OCR language in OCR formats; it is never guessed for other formats. On in the PDF/A, PDF/OCR and PDF/OCR Gray profiles created with new settings. This is a foundation, **not PDF/UA conformance**: tags, reading order and alternative text are not created, and the output is not marked as PDF/UA

## v0.9.5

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
