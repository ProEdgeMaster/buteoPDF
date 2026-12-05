<#
.SYNOPSIS
    Verifies and exports the ButeoPDF audit trail for a SIEM or an audit.

.DESCRIPTION
    Reads the audit files (audit-YYYY-MM.jsonl), checks the hash chain (every line holds the hash of the previous
    one, so a changed, removed or inserted line is detected) and writes the events as JSON lines (as they are),
    CSV, or CEF (ArcSight, Microsoft Sentinel, Splunk and others).

.PARAMETER Path
    An audit file or the audit folder (default: %LOCALAPPDATA%\ButeoPDF\Audit).

.PARAMETER Format
    Json (default), Csv or Cef.

.PARAMETER OutFile
    Output file. Without it the result is written to the pipeline.

.PARAMETER From
    Only events from this UTC date on (optional).

.PARAMETER SkipVerify
    Do not check the hash chain (not recommended).

.EXAMPLE
    .\Export-ButeoAudit.ps1 -Path \server\audit -Format Cef -OutFile audit.cef
#>
[CmdletBinding()]
param(
    [string]$Path = (Join-Path $env:LOCALAPPDATA 'ButeoPDF\Audit'),
    [ValidateSet('Json', 'Csv', 'Cef')][string]$Format = 'Json',
    [string]$OutFile,
    [datetime]$From,
    [switch]$SkipVerify
)

$ErrorActionPreference = 'Stop'
$zero = '0' * 64

function Get-Sha256([string]$text) {
    $sha = [System.Security.Cryptography.SHA256]::Create()
    try { -join ($sha.ComputeHash([System.Text.UTF8Encoding]::new($false).GetBytes($text)) | ForEach-Object { $_.ToString('x2') }) }
    finally { $sha.Dispose() }
}

function Test-AuditFile([string]$file) {
    $previous = $zero; $number = 0
    foreach ($line in [System.IO.File]::ReadAllLines($file, [System.Text.Encoding]::UTF8)) {
        if ([string]::IsNullOrWhiteSpace($line)) { continue }
        $number++
        $event = $line | ConvertFrom-Json
        $cut = $line.LastIndexOf(',"hash":', [System.StringComparison]::Ordinal)
        if ($cut -lt 0 -or $event.prev -ne $previous -or (Get-Sha256 ($line.Substring(0, $cut) + '}')) -ne $event.hash) {
            return $number
        }
        $previous = $event.hash
    }
    return 0
}

# ConvertFrom-Json turns the timestamp into a local DateTime; the audit trail stores UTC text, which is what is exported
function Get-RawTimestamp([string]$line) {
    if ($line -match '"@timestamp":"([^"]+)"') { return $Matches[1] }
    return ''
}

function ConvertTo-CefValue([object]$value) {
    if ($null -eq $value) { return '' }
    ([string]$value).Replace('\', '\').Replace('=', '\=').Replace("`r", ' ').Replace("`n", ' ')
}

function ConvertTo-CefHeader([object]$value) {
    ([string]$value).Replace('\', '\').Replace('|', '\|')
}

function ConvertTo-Cef($event, [string]$line) {
    $severity = if ($event.'event.outcome' -eq 'failure') { 6 } else { 3 }
    $time = [DateTimeOffset]::Parse((Get-RawTimestamp $line), [Globalization.CultureInfo]::InvariantCulture, [Globalization.DateTimeStyles]::AssumeUniversal).ToUnixTimeMilliseconds()
    $header = 'CEF:0|ButeoPDF|ButeoPDF|{0}|{1}|{1} {2}|{3}|' -f (ConvertTo-CefHeader $event.'service.version'),
        (ConvertTo-CefHeader $event.'event.action'), (ConvertTo-CefHeader $event.'event.outcome'), $severity
    $pairs = [ordered]@{
        rt = $time; act = $event.'event.action'; outcome = $event.'event.outcome'; reason = $event.'event.reason'
        suser = $event.'user.name'; suid = $event.'user.id'; sntdom = $event.'user.domain'; shost = $event.'host.name'
        fname = $event.'file.name'; filePath = $event.'file.directory'; fsize = $event.'file.size'
        fileHash = $event.'file.hash.sha256'; externalId = $event.'buteopdf.record_id'
        cs1Label = 'profile'; cs1 = $event.'buteopdf.profile'
        cs2Label = 'destinationType'; cs2 = $event.'buteopdf.destination.type'
        cs3Label = 'destinationAddress'; cs3 = $event.'buteopdf.destination.address'
        cs4Label = 'reference'; cs4 = $event.'buteopdf.reference'
        cs5Label = 'eventId'; cs5 = $event.'event.id'
    }
    $extension = ($pairs.GetEnumerator() | Where-Object { $null -ne $_.Value -and "$($_.Value)" -ne '' } |
        ForEach-Object { '{0}={1}' -f $_.Key, (ConvertTo-CefValue $_.Value) }) -join ' '
    $header + $extension
}

$files = if (Test-Path -LiteralPath $Path -PathType Container) {
    Get-ChildItem -LiteralPath $Path -Filter 'audit-*.jsonl' | Sort-Object Name
} else { Get-Item -LiteralPath $Path }
if (-not $files) { throw "No audit file found in $Path" }

$events = foreach ($file in $files) {
    if (-not $SkipVerify) {
        $bad = Test-AuditFile $file.FullName
        if ($bad -ne 0) { throw "The hash chain of $($file.Name) is broken at line $bad. The file was changed, or a line was removed or inserted." }
        Write-Verbose "$($file.Name): hash chain intact"
    }
    foreach ($line in [System.IO.File]::ReadAllLines($file.FullName, [System.Text.Encoding]::UTF8)) {
        if ([string]::IsNullOrWhiteSpace($line)) { continue }
        $event = $line | ConvertFrom-Json
        if ($PSBoundParameters.ContainsKey('From') -and ([DateTimeOffset]::Parse((Get-RawTimestamp $line), [Globalization.CultureInfo]::InvariantCulture, [Globalization.DateTimeStyles]::AssumeUniversal)).UtcDateTime -lt $From.ToUniversalTime()) { continue }
        [pscustomobject]@{ Line = $line; Event = $event }
    }
}

$result = switch ($Format) {
    'Json' { $events | ForEach-Object { $_.Line } }
    'Cef' { $events | ForEach-Object { ConvertTo-Cef $_.Event $_.Line } }
    'Csv' {
        $columns = '@timestamp', 'event.action', 'event.outcome', 'event.reason', 'user.name', 'user.domain', 'user.id', 'host.name',
            'buteopdf.profile', 'buteopdf.output_format', 'buteopdf.destination.type', 'buteopdf.destination.address',
            'file.name', 'file.directory', 'file.size', 'file.hash.sha256', 'buteopdf.record_id', 'buteopdf.reference', 'event.id', 'prev', 'hash'
        $events | ForEach-Object {
            $row = [ordered]@{}
            foreach ($c in $columns) { $row[$c] = $_.Event.$c }
            $row['@timestamp'] = Get-RawTimestamp $_.Line
            [pscustomobject]$row
        } | ForEach-Object -Begin { $rows = @() } -Process { $rows += $_ } -End {
            if ($PSVersionTable.PSVersion.Major -lt 6) { $rows | ConvertTo-Csv -NoTypeInformation } else { $rows | ConvertTo-Csv }
        }
    }
}

if ($OutFile) { $result | Set-Content -LiteralPath $OutFile -Encoding UTF8; Write-Verbose "Written: $OutFile" } else { $result }
