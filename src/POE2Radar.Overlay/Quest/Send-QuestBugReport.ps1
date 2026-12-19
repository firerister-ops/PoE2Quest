#Requires -Version 7.0
# Manual only. Use the same config directory as PoE2Quest.
$ErrorActionPreference = 'Stop'
$config = $env:POE2RADAR_CONFIG_DIR
if (!$config -or ![IO.Path]::IsPathFullyQualified($config)) {
    $config = Join-Path $PSScriptRoot 'config'
}
$bytes = [IO.File]::ReadAllBytes((Join-Path $config 'quest-summary.json'))
$summary = [Text.Encoding]::UTF8.GetString($bytes) | ConvertFrom-Json
if (!$env:ABF_ACCESS_TOKEN) { throw 'Set ABF_ACCESS_TOKEN to your ABF access token for this command.' }

$buffer = [IO.MemoryStream]::new()
try {
    $zip = [IO.Compression.ZipArchive]::new($buffer, [IO.Compression.ZipArchiveMode]::Create, $true)
    try {
        $entry = $zip.CreateEntry('report/quest-summary.json').Open()
        try { $entry.Write($bytes, 0, $bytes.Length) } finally { $entry.Dispose() }
    } finally { $zip.Dispose() }
    $body = $buffer.ToArray()
} finally { $buffer.Dispose() }

$sha = [Security.Cryptography.SHA256]::Create()
try { $digest = [BitConverter]::ToString($sha.ComputeHash($body)).Replace('-', '').ToLowerInvariant() }
finally { $sha.Dispose() }
$headers = @{
    Authorization = 'Bearer ' + $env:ABF_ACCESS_TOKEN
    'Idempotency-Key' = [guid]::NewGuid().ToString()
    'X-Bug-Report-Mode' = 'manual'
    'X-Bug-Report-Log-Date' = ([datetimeoffset]$summary.updatedUtc).UtcDateTime.ToString('yyyy-MM-dd', [Globalization.CultureInfo]::InvariantCulture)
    'X-Bug-Report-Archive-Sha256' = $digest
    'X-Bug-Report-Client-Version' = $summary.clientVersion
    'X-Bug-Report-Has-Message' = 'false'
}
$result = Invoke-RestMethod -Uri 'https://auth.aibotforge.pro/api/controlpanel/bug-reports' -Method Post -Headers $headers -ContentType 'application/zip' -Body $body
if (!$result.ok) { throw $result.reasonCode }
$result
