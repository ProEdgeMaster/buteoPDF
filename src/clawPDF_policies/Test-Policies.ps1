<#
.SYNOPSIS
    Checks the ButeoPDF Group Policy templates for consistency.

.DESCRIPTION
    - ButeoPDF.admx and every .adml are well-formed XML.
    - Every $(string.X) and $(presentation.X) used by the ADMX exists in each language.
    - All languages define exactly the same string ids (nothing untranslated, nothing extra).
    - Every policy value name matches a constant of PolicyNames.cs, so the template and the application agree.
    Run it before shipping a change to the templates. Exit code 0 = everything is consistent.
#>
param(
    [string]$PolicyDir = $PSScriptRoot,
    [string]$NamesFile = (Join-Path $PSScriptRoot '..\clawPDF.Core\Policies\PolicyNames.cs')
)

$ErrorActionPreference = 'Stop'
$errors = New-Object System.Collections.Generic.List[string]
function Fail($m) { $errors.Add($m); Write-Host "  FAIL  $m" -ForegroundColor Red }

$admxPath = Join-Path $PolicyDir 'ButeoPDF.admx'
[xml]$admx = Get-Content $admxPath -Raw -Encoding UTF8
$ns = New-Object System.Xml.XmlNamespaceManager($admx.NameTable)
$ns.AddNamespace('p', 'http://schemas.microsoft.com/GroupPolicy/2006/07/PolicyDefinitions')

# ids referenced by the ADMX
$text = Get-Content $admxPath -Raw -Encoding UTF8
$usedStrings = [regex]::Matches($text, '\$\(string\.([A-Za-z0-9_]+)\)') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique
$usedPres = [regex]::Matches($text, '\$\(presentation\.([A-Za-z0-9_]+)\)') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique

# value names written by the ADMX
$policyNodes = $admx.SelectNodes('//p:policy', $ns)
$valueNames = @()
foreach ($pol in $policyNodes) {
    if ($pol.valueName) { $valueNames += $pol.valueName }
    foreach ($el in $pol.SelectNodes('p:elements/*', $ns)) { if ($el.valueName) { $valueNames += $el.valueName } }
    if ($pol.key -ne 'SOFTWARE\Policies\ButeoPDF') { Fail "policy $($pol.name) writes to '$($pol.key)' instead of SOFTWARE\Policies\ButeoPDF" }
}
Write-Host ("ADMX: {0} policies, {1} value names" -f $policyNodes.Count, $valueNames.Count)

# value names of the application
$csNames = [regex]::Matches((Get-Content $NamesFile -Raw), 'public const string \w+ = "([^"]+)"') | ForEach-Object { $_.Groups[1].Value }
foreach ($v in $valueNames) { if ($csNames -notcontains $v) { Fail "ADMX value '$v' is not read by the application (PolicyNames.cs)" } }
foreach ($c in $csNames) { if ($valueNames -notcontains $c) { Fail "application policy '$c' has no policy in the ADMX" } }

$idSets = @{}
foreach ($dir in Get-ChildItem $PolicyDir -Directory) {
    $adml = Join-Path $dir.FullName 'ButeoPDF.adml'
    if (-not (Test-Path $adml)) { continue }
    Write-Host "ADML $($dir.Name)"
    [xml]$x = Get-Content $adml -Raw -Encoding UTF8
    $n2 = New-Object System.Xml.XmlNamespaceManager($x.NameTable)
    $n2.AddNamespace('p', 'http://schemas.microsoft.com/GroupPolicy/2006/07/PolicyDefinitions')
    $ids = @($x.SelectNodes('//p:stringTable/p:string', $n2) | ForEach-Object { $_.id })
    $pres = @($x.SelectNodes('//p:presentationTable/p:presentation', $n2) | ForEach-Object { $_.id })
    $idSets[$dir.Name] = $ids

    if (($ids | Group-Object | Where-Object Count -gt 1)) { Fail "$($dir.Name): duplicate string ids" }
    foreach ($s in $usedStrings) { if ($ids -notcontains $s) { Fail "$($dir.Name): missing string '$s'" } }
    foreach ($s in $ids) { if ($usedStrings -notcontains $s) { Fail "$($dir.Name): string '$s' is not used by the ADMX" } }
    foreach ($s in $usedPres) { if ($pres -notcontains $s) { Fail "$($dir.Name): missing presentation '$s'" } }
    foreach ($s in $x.SelectNodes('//p:stringTable/p:string', $n2)) { if ([string]::IsNullOrWhiteSpace($s.InnerText)) { Fail "$($dir.Name): empty string '$($s.id)'" } }

    # every element of the ADMX has a control in the presentation
    foreach ($pol in $policyNodes) {
        foreach ($el in $pol.SelectNodes('p:elements/*', $ns)) {
            if (-not $x.SelectSingleNode("//p:presentation[@id='$($pol.name)']//*[@refId='$($el.id)']", $n2)) {
                Fail "$($dir.Name): element $($el.id) of $($pol.name) has no control in the presentation"
            }
        }
    }
}

# the languages must define the same ids
$langs = @($idSets.Keys)
for ($i = 1; $i -lt $langs.Count; $i++) {
    $diff = Compare-Object $idSets[$langs[0]] $idSets[$langs[$i]]
    foreach ($d in $diff) { Fail "$($langs[0]) and $($langs[$i]) differ at '$($d.InputObject)'" }
}

if ($errors.Count -eq 0) { Write-Host "OK: templates are consistent ($($langs -join ', '))" -ForegroundColor Green; exit 0 }
Write-Host "$($errors.Count) problem(s)" -ForegroundColor Red
exit 1
