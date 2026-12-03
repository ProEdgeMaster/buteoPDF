<#
.SYNOPSIS
    Builds the 64-bit clawPDF MSI with WiX Toolset 5 from the Release build output.

.DESCRIPTION
    Prerequisites (per user, no administrator needed):
        dotnet tool install --global wix --version 5.0.2
        wix extension add -g WixToolset.UI.wixext/5.0.2
    The solution must be built first: MSBuild clawPDF.sln -p:Configuration=Release -p:Platform=x64 -p:SignAssembly=false
    (the clawmon x64 monitor and SetupHelper.exe come from that build).
.EXAMPLE
    .\Build-Msi.ps1
#>
param(
    [string]$BuildDir = (Join-Path $PSScriptRoot '..\_Build\Release'),
    [string]$OutputDir = (Join-Path $PSScriptRoot '..\_MSI'),
    [switch]$SkipGenerate
)

$ErrorActionPreference = 'Stop'
$env:PATH += ";$env:USERPROFILE\.dotnet\tools"
$BuildDir = (Resolve-Path $BuildDir).Path

$exeVersion = (Get-Item (Join-Path $BuildDir 'ButeoPDF.exe')).VersionInfo.FileVersion
$version = ($exeVersion -split '\.')[0..2] -join '.'          # the MSI product version has three parts
New-Item -ItemType Directory -Force $OutputDir | Out-Null
$msi = Join-Path (Resolve-Path $OutputDir).Path "ButeoPDF_${version}_setup_x64.msi"

if (-not $SkipGenerate) { & (Join-Path $PSScriptRoot 'Update-WixFiles.ps1') -BuildDir $BuildDir }

& wix build -arch x64 `
    -ext WixToolset.UI.wixext `
    -d "BuildDir=$BuildDir" -d "SrcDir=$((Split-Path (Split-Path $BuildDir -Parent) -Parent))" -d "ProductVersion=$version" `
    -o $msi `
    (Join-Path $PSScriptRoot 'clawPDF.wxs') (Join-Path $PSScriptRoot 'Files.wxs')
if ($LASTEXITCODE -ne 0) { throw "wix build failed ($LASTEXITCODE)" }

$info = Get-Item $msi
Write-Host ("{0}  {1:N1} MB" -f $info.FullName, ($info.Length / 1MB))
