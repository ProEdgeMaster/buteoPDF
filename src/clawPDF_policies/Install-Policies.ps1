<#
.SYNOPSIS
    Copies the ButeoPDF Group Policy templates (ADMX + ADML) to a policy definitions folder.

.DESCRIPTION
    Active Directory (recommended): copy to the Central Store of the domain, once, from any domain-joined computer:
        .\Install-Policies.ps1 -CentralStore
    This writes to \\<domain>\SYSVOL\<domain>\Policies\PolicyDefinitions and needs the right to write there
    (Domain Admins / Group Policy Creator Owners). Existing files are replaced; a backup copy is kept next to them.

    Single computer (testing with gpedit.msc, needs administrator):
        .\Install-Policies.ps1 -Local

    Any other folder (for example a staging share):
        .\Install-Policies.ps1 -Destination D:\PolicyDefinitions
.PARAMETER WhatIf
    Shows what would be copied without copying.
#>
[CmdletBinding(SupportsShouldProcess)]
param(
    [switch]$CentralStore,
    [switch]$Local,
    [string]$Destination,
    [string]$Domain = $env:USERDNSDOMAIN
)

$ErrorActionPreference = 'Stop'
$source = $PSScriptRoot

if (($CentralStore.IsPresent + $Local.IsPresent + [bool]$Destination) -ne 1) {
    throw 'Choose exactly one of -CentralStore, -Local or -Destination <folder>.'
}
if ($CentralStore) {
    if (-not $Domain) { throw 'This computer is not in a domain (USERDNSDOMAIN is empty). Use -Domain <dns name> or -Destination.' }
    $Destination = "\\$Domain\SYSVOL\$Domain\Policies\PolicyDefinitions"
}
elseif ($Local) { $Destination = Join-Path $env:SystemRoot 'PolicyDefinitions' }

if (-not (Test-Path $Destination)) { throw "Destination not found: $Destination" }

$files = @(Get-Item (Join-Path $source 'ButeoPDF.admx'))
$languages = Get-ChildItem $source -Directory | Where-Object { Test-Path (Join-Path $_.FullName 'ButeoPDF.adml') }
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'

function Copy-WithBackup($from, $to) {
    if ((Test-Path $to) -and $PSCmdlet.ShouldProcess($to, 'back up the existing file')) {
        Copy-Item $to "$to.$stamp.bak" -Force
    }
    if ($PSCmdlet.ShouldProcess($to, 'copy template')) {
        Copy-Item $from $to -Force
        Write-Host "  $to"
    }
}

Write-Host "Destination: $Destination"
foreach ($f in $files) { Copy-WithBackup $f.FullName (Join-Path $Destination $f.Name) }
foreach ($lang in $languages) {
    $langDir = Join-Path $Destination $lang.Name
    if (-not (Test-Path $langDir)) {
        if ($PSCmdlet.ShouldProcess($langDir, 'create language folder')) { New-Item -ItemType Directory $langDir | Out-Null }
        elseif ($WhatIfPreference) { }
    }
    Copy-WithBackup (Join-Path $lang.FullName 'ButeoPDF.adml') (Join-Path $langDir 'ButeoPDF.adml')
}
Write-Host 'Done. Open the Group Policy Management Editor: Administrative Templates > ButeoPDF.'
