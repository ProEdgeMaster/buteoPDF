# Third-party binaries

Binary files that are stored in this repository (as regular files, not Git LFS) and not built from source here.
Update this file whenever one of them is replaced.

## Ghostscript 10.08.0

| File | Location | SHA-256 |
|---|---|---|
| `gsdll32.dll` | `src/clawPDF/gsdll32.dll` | `f40aa175c363f382542ecd0f63be1ca4588426b47dc3fe1d710e58d6ec374666` |
| `gsdll64.dll` | `src/clawPDF/gsdll64.dll` | `a134ed0d3af749bdab93c66029180e676d36d9cc624c192ea287f73c891fb0af` |

- Origin: official Artifex release `gs10080` (`https://github.com/ArtifexSoftware/ghostpdl-downloads/releases/tag/gs10080`).
- Extracted with 7-Zip from `bin\gsdll32.dll` / `bin\gsdll64.dll` of the installers below. The installers were not run.
- License: AGPL / Artifex commercial (see https://ghostscript.com/licensing/).

| Installer | SHA-256 (published by GitHub for the release asset) |
|---|---|
| `gs10080w32.exe` | `42f9e97ea2580bc24e2604cc03a2213bdba6094869dbe9f8ede50f8dd86b7463` |
| `gs10080w64.exe` | `52a91b8bf09298788d7a57b9206127026c23eacd75405f0a131e26dc381dce50` |

To verify a DLL: download the installer, check its SHA-256 against the table above, extract the DLL and compare
its SHA-256 with the one in the first table.

## PresentationFramework.Aero2.dll (no longer bundled)

Earlier versions shipped a copy of this Microsoft WPF theme assembly next to `clawPDF.exe`. It was removed in 0.9.4:
the application now requires .NET Framework 4.8.1 (Windows 10 or later), where the assembly is always present in the
GAC. The themes only use `SystemDropShadowChrome` from it, and a bundled copy overrides the one that Windows
updates, which can cause version mismatches.

## Tesseract language data (OCR)

Location: `src/lib/tessdata/` (copied next to the program as `tessdata\`; Ghostscript's OCR device reads it through
`TESSDATA_PREFIX`). All five files have exactly the size of the files in the official `tessdata_best` repository
(`https://github.com/tesseract-ocr/tessdata_best`). License: Apache 2.0.

| File | Bytes | SHA-256 |
|---|---|---|
| `deu.traineddata` | 8628461 | `8407331d6aa0229dc927685c01a7938fc5a641d1a9524f74838cdac599f0d06e` |
| `eng.traineddata` | 15400601 | `8280aed0782fe27257a68ea10fe7ef324ca0f8d85bd2fd145d1c2b560bcb66ba` |
| `fra.traineddata` | 3972885 | `907743d98915c91a3906dfbf6e48b97598346698fe53aaa797e1a064ffcac913` |
| `por.traineddata` | 8159939 | `711de9dbb8052067bd42f16b9119967f30bada80d57e2ef24f65d09f531adb04` |
| `spa.traineddata` | 13570187 | `e2c1ffdad8b30f26c45d4017a9183d3a7f9aa69e59918be4f88b126fac99ab2c` |

`por.traineddata` was added in 0.9.4. It was downloaded from
`https://raw.githubusercontent.com/tesseract-ocr/tessdata_best/main/por.traineddata`; its size and its git blob SHA-1
(`01743fdba931e706f79d86620ce18424036220f2`) match the ones the GitHub API reports for that file. For the other four
only the size was compared. The default OCR language of new profiles is `por+eng`.

## Installer packages

`.msi` files are not stored in the repository (`*.msi` is ignored). Publish them as GitHub Releases.
