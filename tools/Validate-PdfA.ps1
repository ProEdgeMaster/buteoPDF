<#
.SYNOPSIS
    Validates PDF/A files with veraPDF (https://verapdf.org), the reference validator.

.DESCRIPTION
    Run it on files written by ButeoPDF before turning on "In PDF/A files also write reference, department,
    classification and text recognition" (the extension schema), and after every upgrade of Ghostscript or iText.
    Needs veraPDF installed (the command verapdf on the PATH, or -VeraPdf with the path of verapdf.bat).

.PARAMETER Path
    A PDF file or a folder with PDF files.

.PARAMETER Flavour
    PDF/A flavour: 1b, 2b (default) or 3b.

.EXAMPLE
    .\Validate-PdfA.ps1 -Path D:\Atas -Flavour 2b
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Path,
    [ValidateSet('1b', '2b', '3b')][string]$Flavour = '2b',
    [string]$VeraPdf = 'verapdf'
)

$ErrorActionPreference = 'Stop'
if (-not (Get-Command $VeraPdf -ErrorAction SilentlyContinue)) {
    throw "veraPDF was not found. Install it from https://verapdf.org/software/ or pass -VeraPdf with the path of verapdf.bat."
}

$files = if (Test-Path -LiteralPath $Path -PathType Container) { Get-ChildItem -LiteralPath $Path -Filter *.pdf -Recurse } else { Get-Item -LiteralPath $Path }
$failed = 0
foreach ($file in $files) {
    $xml = & $VeraPdf --flavour $Flavour --format xml $file.FullName | Out-String
    $compliant = $xml -match 'isCompliant="true"'
    if (-not $compliant) { $failed++ }
    '{0}  {1}' -f $(if ($compliant) { 'PASS' } else { 'FAIL' }), $file.FullName
    if (-not $compliant) {
        [regex]::Matches($xml, '<rule specification="[^"]*" clause="([^"]*)"[^>]*failedChecks="(\d+)"') |
            ForEach-Object { '      clause {0}: {1} failed check(s)' -f $_.Groups[1].Value, $_.Groups[2].Value }
    }
}
if ($failed -gt 0) { exit 1 }
