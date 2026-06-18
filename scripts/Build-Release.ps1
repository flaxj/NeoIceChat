[CmdletBinding()]
param(
    [string]$Version = '0.1.0',
    [switch]$SkipInstaller,
    [switch]$SkipRestore
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$artifacts = Join-Path $root 'artifacts'
$publish = Join-Path $artifacts 'publish\win-x64'
New-Item -ItemType Directory -Path $artifacts -Force | Out-Null

if (-not $SkipRestore) {
    dotnet restore (Join-Path $root 'NeoIceChat.slnx')
    if ($LASTEXITCODE -ne 0) { throw 'Package restore failed.' }
    if (-not $SkipInstaller) {
        dotnet restore (Join-Path $root 'packaging\wix\NeoIceChat.Installer.wixproj')
        if ($LASTEXITCODE -ne 0) { throw 'WiX package restore failed.' }
    }
}

dotnet test (Join-Path $root 'NeoIceChat.slnx') --configuration Release --no-restore -p:Version=$Version
if ($LASTEXITCODE -ne 0) { throw 'Release tests failed.' }

dotnet publish (Join-Path $root 'src\NeoIceChat.App\NeoIceChat.App.csproj') `
    --configuration Release --runtime win-x64 --self-contained true --no-restore `
    -p:Version=$Version -p:PublishSingleFile=false -p:PublishTrimmed=false `
    --output $publish
if ($LASTEXITCODE -ne 0) { throw 'Publish failed.' }
if (Test-Path -LiteralPath (Join-Path $publish 'portable.flag')) {
    Remove-Item -LiteralPath (Join-Path $publish 'portable.flag') -Force
}

$portable = Join-Path $artifacts 'portable\win-x64'
if (Test-Path -LiteralPath $portable) { Remove-Item -LiteralPath $portable -Recurse -Force }
New-Item -ItemType Directory -Path $portable -Force | Out-Null
Copy-Item -Path (Join-Path $publish '*') -Destination $portable -Recurse
New-Item -ItemType File -Path (Join-Path $portable 'portable.flag') -Force | Out-Null
$zip = Join-Path $artifacts "NeoIceChat-$Version-win-x64-portable.zip"
Compress-Archive -Path (Join-Path $portable '*') -DestinationPath $zip -Force
& (Join-Path $PSScriptRoot 'Generate-Sbom.ps1') -Version $Version

if (-not $SkipInstaller) {
    dotnet build (Join-Path $root 'packaging\wix\NeoIceChat.Installer.wixproj') `
        --configuration Release --no-restore -p:NeoIceChatVersion=$Version -p:PublishDir=$publish
    if ($LASTEXITCODE -ne 0) { throw 'MSI build failed.' }
}

Get-ChildItem -LiteralPath $artifacts -File | Where-Object Extension -In @('.zip', '.msi', '.json') | ForEach-Object {
    $hash = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    "$hash  $($_.Name)" | Set-Content -LiteralPath ($_.FullName + '.sha256') -Encoding ascii
}

Write-Output "Release artifacts: $artifacts"
