[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string]$Project,

    [string]$Configuration = 'Release',

    [string]$OutputDirectory = ''
)

$ErrorActionPreference = 'Stop'
if ([string]::IsNullOrWhiteSpace($OutputDirectory)) {
    $OutputDirectory = Join-Path $PSScriptRoot '..\artifacts\plugins'
}
$projectPath = (Resolve-Path -LiteralPath $Project).Path
$projectDirectory = Split-Path -Parent $projectPath
$manifestPath = Join-Path $projectDirectory 'plugin.json'
if (-not (Test-Path -LiteralPath $manifestPath)) {
    throw "plugin.json was not found beside $projectPath"
}

dotnet build $projectPath --configuration $Configuration --no-restore
if ($LASTEXITCODE -ne 0) { throw 'Plugin build failed.' }

$projectName = [IO.Path]::GetFileNameWithoutExtension($projectPath)
$publishDirectory = Join-Path $projectDirectory "bin\$Configuration\net11.0-windows"
$manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
$staging = Join-Path ([IO.Path]::GetTempPath()) ("NeoIceChat.Plugin." + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $staging -Force | Out-Null
try {
    Get-ChildItem -LiteralPath $publishDirectory -File | Where-Object {
        $_.Name -notin @('NeoIceChat.Plugin.Abstractions.dll', 'NeoIceChat.Plugin.Abstractions.pdb', 'plugin.json')
    } | Copy-Item -Destination $staging

    $files = [ordered]@{}
    Get-ChildItem -LiteralPath $staging -File -Recurse | ForEach-Object {
        $relative = $_.FullName.Substring($staging.TrimEnd('\').Length + 1).Replace('\', '/')
        $files[$relative] = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    }
    $manifest.files = $files
    $manifest | ConvertTo-Json -Depth 10 | Set-Content -LiteralPath (Join-Path $staging 'plugin.json') -Encoding utf8

    New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null
    $package = Join-Path $OutputDirectory ("{0}-{1}.neoplugin" -f $manifest.id, $manifest.version)
    $zipPackage = $package + '.zip'
    Compress-Archive -Path (Join-Path $staging '*') -DestinationPath $zipPackage -Force
    Move-Item -LiteralPath $zipPackage -Destination $package -Force
    Write-Output $package
}
finally {
    if (Test-Path -LiteralPath $staging) { Remove-Item -LiteralPath $staging -Recurse -Force }
}
