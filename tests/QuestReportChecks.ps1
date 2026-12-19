#Requires -Version 7.0
# Run in a separate pwsh process. The sender resolves this local stub instead of the cmdlet.
$ErrorActionPreference = 'Stop'
$root = Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid().ToString())
$sender = Join-Path $PSScriptRoot '../src/POE2Radar.Overlay/bin/x64/Quest/net10.0-windows/Send-QuestBugReport.ps1'
$requests = @{ CountSent = 0 }
function Invoke-RestMethod($Uri, $Method, $Headers, $ContentType, [byte[]]$Body) {
    $requests.CountSent++
    if ($Uri -ne 'https://auth.aibotforge.pro/api/controlpanel/bug-reports' -or
        $Method -ne 'Post' -or $ContentType -ne 'application/zip' -or
        $Headers.Authorization -ne 'Bearer offline-only' -or
        $Headers['X-Bug-Report-Mode'] -cne 'manual' -or
        $Headers['X-Bug-Report-Log-Date'] -ne '2026-12-17' -or
        $Headers['X-Bug-Report-Client-Version'] -ne '1.2.3' -or
        $Headers['X-Bug-Report-Has-Message'] -ne 'false' -or
        ![guid]::Parse($Headers['Idempotency-Key'])) { throw 'Incorrect upload metadata' }
    $stream = [IO.MemoryStream]::new($Body)
    try {
        $hash = (Get-FileHash -InputStream $stream -Algorithm SHA256).Hash
        if ($hash -ne $Headers['X-Bug-Report-Archive-Sha256']) { throw 'Invalid checksum' }
        $stream.Position = 0
        $zip = [IO.Compression.ZipArchive]::new($stream, [IO.Compression.ZipArchiveMode]::Read)
        try {
            if ($zip.Entries.Count -ne 1) { throw 'Unexpected attachment' }
            $reader = [IO.StreamReader]::new($zip.GetEntry('report/quest-summary.json').Open())
            try { if ($reader.ReadToEnd() -cne $sample) { throw 'Incorrect content' } }
            finally { $reader.Dispose() }
        } finally { $zip.Dispose() }
    } finally { $stream.Dispose() }
    if ($requests.CountSent -eq 1) { return @{ok=$true;reportId='mock-id'} }
    return @{ok=$false;reasonCode='invalid_report_metadata'}
}

$previousConfig = $env:POE2RADAR_CONFIG_DIR
$previousToken = $env:ABF_ACCESS_TOKEN
try {
    $env:POE2RADAR_CONFIG_DIR = $root
    $env:ABF_ACCESS_TOKEN = 'offline-only'
    [void][IO.Directory]::CreateDirectory($root)
    $sample = '{"product":"PoE2Quest","updatedUtc":"2026-12-17T22:30:00+00:00","clientVersion":"1.2.3"}'
    [IO.File]::WriteAllText((Join-Path $root 'quest-summary.json'),$sample)
    [IO.File]::WriteAllText((Join-Path $root 'private.json'),'not for upload')
    if ((& $sender).reportId -ne 'mock-id') { throw 'Missing receipt' }
    try { & $sender; throw 'Missing rejection' }
    catch { if ($_.Exception.Message -ne 'invalid_report_metadata') { throw } }
    if ($requests.CountSent -ne 2) { throw 'Unexpected request count' }
    'OK manual report, private data excluded, SHA256, receipt and server rejection'
} finally {
    $env:ABF_ACCESS_TOKEN = $previousToken
    $env:POE2RADAR_CONFIG_DIR = $previousConfig
    if ([IO.Directory]::Exists($root)) { [IO.Directory]::Delete($root,$true) }
}
