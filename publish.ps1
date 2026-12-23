#Requires -Version 5.1
param([switch]$SignUpdate)
# Run from the repository root on Windows x64.
$ErrorActionPreference = 'Stop'
$version = ([xml](Get-Content -Raw Directory.Build.props)).Project.PropertyGroup.Version
$project = 'src/POE2Radar.Overlay'
$publish = "$project/bin/x64/Quest/net10.0-windows/win-x64/publish"
$archive = "artifacts/PoE2Quest-v$version-win-x64.zip"

dotnet publish "$project/POE2Radar.Overlay.csproj" -c Quest -r win-x64 --self-contained true `
    -p:Platform=x64 -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true -p:DebugType=none -p:DebugSymbols=false `
    -p:RuntimeFrameworkVersion=10.0.15 -p:ContinuousIntegrationBuild=true `
    --disable-build-servers -o $publish
if ($LASTEXITCODE) { exit $LASTEXITCODE }

$assets = [string](Get-Content -Raw "$project/obj/project.assets.json")
$packages = [regex]::Match($assets, '"packagesPath":\s*("[^"]+")').Groups[1].Value | ConvertFrom-Json
foreach ($id in 'microsoft.netcore.app.runtime.win-x64', 'microsoft.windowsdesktop.app.runtime.win-x64') {
    $folder = Join-Path $packages "$id/10.0.15"
    Get-ChildItem -LiteralPath $folder -File |
        Where-Object { $_.Name -like 'LICENSE*' -or $_.Name -like 'THIRD-PARTY-NOTICES*' } |
        ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination "$publish/$id-$($_.Name)" }
}
Copy-Item -LiteralPath 'README.md','LICENSE','THIRD-PARTY-NOTICES.md' -Destination $publish
$files = @('PoE2Quest.exe','Send-QuestBugReport.ps1','README.md','LICENSE','THIRD-PARTY-NOTICES.md',
    'microsoft.netcore.app.runtime.win-x64-LICENSE.TXT',
    'microsoft.netcore.app.runtime.win-x64-THIRD-PARTY-NOTICES.TXT',
    'microsoft.windowsdesktop.app.runtime.win-x64-LICENSE')
[void](New-Item -ItemType Directory -Force artifacts)
Compress-Archive -LiteralPath ($files | ForEach-Object { Join-Path $publish $_ }) -DestinationPath $archive
Get-FileHash -Algorithm SHA256 -LiteralPath $archive
if ($SignUpdate) {
    $channel = if ($version -like '*-beta.*') { 'Beta' } else { 'Stable' }
    $zh = (Get-FileHash -LiteralPath $archive).Hash
    $eh = (Get-FileHash -LiteralPath "$publish/PoE2Quest.exe").Hash
    $payload = [string]::Join("`n", @('PoE2Quest-win-x64',$channel,$version,$zh,$eh))
    $key = [Security.Cryptography.CngKey]::Open('PoE2Quest.Release.v1')
    $signer = [Security.Cryptography.ECDsaCng]::new($key)
    try {
        $signer.HashAlgorithm = [Security.Cryptography.CngAlgorithm]::Sha256
        $sig = [Convert]::ToBase64String($signer.SignData([Text.Encoding]::UTF8.GetBytes($payload)))
        $manifest = [ordered]@{Channel=$channel;Version=$version;ZipHash=$zh;ExeHash=$eh;Signature=$sig}
        [IO.File]::WriteAllText("$PWD/artifacts/update.json", ($manifest | ConvertTo-Json -Depth 2), [Text.UTF8Encoding]::new($false))
    } finally { $signer.Dispose(); $key.Dispose() }
}
