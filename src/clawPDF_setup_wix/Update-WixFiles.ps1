<#
.SYNOPSIS
    Generates Files.wxs (the list of installed files) from the Release build output.

.DESCRIPTION
    The build output folder (src\_Build\Release) is the reference for WHAT is installed: every file in it ends up in
    the 64-bit package, except what is listed as excluded below. Build the solution first:
        MSBuild clawPDF.sln -p:Configuration=Release -p:Platform=x64 -p:SignAssembly=false -restore

    Left out on purpose:
      - symbol files (*.pdb), XML documentation (*.xml) and native build artefacts (*.lib, *.exp, *.ilk, *.iobj, *.ipdb)
      - gsdll32.dll (the application is 64-bit and loads gsdll64.dll)
      - the clawmon Win32 and ARM64 folders (SetupHelper picks clawmon\x64 on 64-bit Windows)
      - leftovers of the old product name (clawPDF.* and clawSoft.* in the output folder): they are reported, not installed
    Files that do not come from the build output are listed in $extras below.

    The script fails if a file the product cannot work without is missing, or if the output contains a folder it does
    not know where to install. Run it again whenever files are added to or removed from the product.
.EXAMPLE
    .\Update-WixFiles.ps1
#>
param(
    [string]$BuildDir = (Join-Path $PSScriptRoot '..\_Build\Release'),
    [string]$Output = (Join-Path $PSScriptRoot 'Files.wxs')
)

$ErrorActionPreference = 'Stop'
$BuildDir = (Resolve-Path $BuildDir).Path.TrimEnd('\')
$srcRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path.TrimEnd('\')   # <repo>\src

# folder of the build output (relative) -> directory id in clawPDF.wxs
$folders = [ordered]@{
    ''              = 'INSTALLFOLDER'
    'languages'     = 'DIR_languages'
    'fonts'         = 'DIR_fonts'
    'docs\licenses' = 'DIR_licenses'
    'tessdata'      = 'DIR_tessdata'
    'clawmon\x64'   = 'DIR_clawmon_x64'
}
$structuralFolders = @('clawmon', 'docs')                  # only contain the folders above
$ignoredFolders = @('clawmon\Win32', 'clawmon\ARM64')      # not part of the 64-bit package
$excludeNames = @('gsdll32.dll')
$excludePatterns = @('*.pdb', '*.xml', '*.lib', '*.exp', '*.ilk', '*.iobj', '*.ipdb')
$staleNamePatterns = @('clawPDF.*', 'clawSoft.*')

# files that are installed but are not in the build output (source path relative to <repo>\src)
$extras = @(
    @{ Dir = 'INSTALLFOLDER'; Name = 'clawPDF.ico'; Source = 'clawPDF\clawPDF.ico' }
)

# the product does not work without these
$required = @(
    'ButeoPDF.exe', 'ButeoPDF.exe.config', 'ButeoPDF.Bridge.exe', 'SetupHelper.exe', 'gsdll64.dll', 'NLog.dll',
    'FluentFTP.dll', 'languages\English.ini', 'tessdata\eng.traineddata', 'clawmon\x64\clawmon.dll', 'clawmon\x64\clawmonui.dll'
)

$fixedIds = @{ 'SetupHelper.exe' = 'SetupHelperExe'; 'ButeoPDF.exe' = 'ButeoPDFExe' }   # SetupHelperExe is referenced by clawPDF.wxs

# --- collect -----------------------------------------------------------------------------------------------------
$items = New-Object System.Collections.Generic.List[object]
$stale = New-Object System.Collections.Generic.List[string]

foreach ($dir in Get-ChildItem $BuildDir -Recurse -Directory) {
    $rel = $dir.FullName.Substring($BuildDir.Length + 1)
    $known = $folders.Contains($rel) -or ($structuralFolders -contains $rel) -or ($ignoredFolders -contains $rel)
    if (-not $known) { throw "The build output has a folder that is not part of the package layout: '$rel'. Add it to `$folders (or `$ignoredFolders) in this script." }
}

foreach ($file in Get-ChildItem $BuildDir -Recurse -File) {
    $relDir = (Split-Path $file.FullName.Substring($BuildDir.Length + 1) -Parent)
    if ($ignoredFolders -contains $relDir) { continue }
    if ($excludeNames -contains $file.Name) { continue }
    if ($excludePatterns | Where-Object { $file.Name -like $_ }) { continue }
    if ($staleNamePatterns | Where-Object { $file.Name -like $_ }) { $stale.Add($file.FullName.Substring($BuildDir.Length + 1)); continue }
    if (-not $folders.Contains($relDir)) { throw "No install folder for '$($file.FullName.Substring($BuildDir.Length + 1))'." }

    $items.Add([pscustomobject]@{
        Dir    = $folders[$relDir]
        Name   = $file.Name
        Source = '$(var.BuildDir)\' + $file.FullName.Substring($BuildDir.Length + 1)
    })
}

foreach ($e in $extras) {
    $full = Join-Path $srcRoot $e.Source
    if (-not (Test-Path $full)) { throw "File not found: $full" }
    $items.Add([pscustomobject]@{ Dir = $e.Dir; Name = $e.Name; Source = '$(var.SrcDir)\' + $e.Source })
}

# --- checks ------------------------------------------------------------------------------------------------------
$missing = @()
foreach ($r in $required) {
    $relDir = Split-Path $r -Parent
    $leaf = Split-Path $r -Leaf
    $dirId = $folders[$relDir]
    if (-not ($items | Where-Object { $_.Dir -eq $dirId -and $_.Name -eq $leaf })) { $missing += $r }
}
if ($missing) { throw ("The build output is incomplete, these files are missing:`n  " + ($missing -join "`n  ") + "`nBuild the solution first.") }

$dupes = $items | Group-Object { "$($_.Dir)|$($_.Name)".ToLowerInvariant() } | Where-Object Count -gt 1
if ($dupes) { throw ("Duplicate file in the package: " + (($dupes | ForEach-Object Name) -join ', ')) }

if ($stale.Count) {
    Write-Warning ("Old-name files in the build output were NOT installed (delete them or rebuild with -t:Rebuild):`n  " + ($stale -join "`n  "))
}

# --- write -------------------------------------------------------------------------------------------------------
$sb = New-Object System.Text.StringBuilder
[void]$sb.AppendLine('<?xml version="1.0" encoding="utf-8"?>')
[void]$sb.AppendLine('<!-- Generated by Update-WixFiles.ps1 from the Release build output. Do not edit by hand. -->')
[void]$sb.AppendLine('<Wix xmlns="http://wixtoolset.org/schemas/v4/wxs">')
[void]$sb.AppendLine('  <Fragment>')
[void]$sb.AppendLine('    <ComponentGroup Id="ProductFiles">')
$i = 0
foreach ($it in ($items | Sort-Object { [array]::IndexOf(@($folders.Values), $_.Dir) }, Name)) {
    $i++
    $fileId = if ($it.Dir -eq 'INSTALLFOLDER' -and $fixedIds.ContainsKey($it.Name)) { $fixedIds[$it.Name] } else { 'f{0:D3}' -f $i }
    $nameXml = [Security.SecurityElement]::Escape($it.Name)
    $srcXml = [Security.SecurityElement]::Escape($it.Source)
    [void]$sb.AppendLine(('      <Component Id="c{0:D3}" Directory="{1}" Guid="*">' -f $i, $it.Dir))
    [void]$sb.AppendLine(('        <File Id="{0}" Name="{1}" Source="{2}" KeyPath="yes" />' -f $fileId, $nameXml, $srcXml))
    [void]$sb.AppendLine('      </Component>')
}
[void]$sb.AppendLine('    </ComponentGroup>')
[void]$sb.AppendLine('  </Fragment>')
[void]$sb.AppendLine('</Wix>')
[IO.File]::WriteAllText($Output, $sb.ToString(), (New-Object Text.UTF8Encoding($false)))
Write-Host ("Files.wxs: {0} files" -f $i)
