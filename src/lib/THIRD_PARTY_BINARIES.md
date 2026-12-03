# Third-party binaries

Binary files that are stored in this repository (via Git LFS) and not built from source here.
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

## PresentationFramework.Aero2.dll

| File | Location | SHA-256 |
|---|---|---|
| `PresentationFramework.Aero2.dll` | `src/lib/PresentationFramework.Aero2.dll` | `13d6a6efe20663ca114ed560144b2fb1eaedc097a45e3636ac9a718a3e326ee7` |

- Version 4.0.0.0 (Microsoft, .NET Framework WPF theme assembly), 250784 bytes.
- Origin: added in the upstream commit `514cd0f` (0.9.2.3). The exact source is not documented there; it is a copy
  of the Microsoft assembly and was not verified against a Microsoft download.
- It is copied next to `clawPDF.exe` by the post-build step. Because the .NET Framework loads an assembly from the
  application folder before the GAC, this copy overrides the one installed with Windows. It differs from the
  Windows 11 version (250680 bytes), so review whether it is still needed.

## Installer packages

`.msi` files are not stored in the repository (`*.msi` is ignored). Publish them as GitHub Releases.
