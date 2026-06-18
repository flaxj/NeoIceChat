[CmdletBinding()]
param(
    [string]$AssetsFile = '',
    [string]$OutputPath = '',
    [string]$Version = '0.1.0'
)

$ErrorActionPreference = 'Stop'
if ([string]::IsNullOrWhiteSpace($AssetsFile)) {
    $AssetsFile = Join-Path $PSScriptRoot '..\src\NeoIceChat.App\obj\project.assets.json'
}
if ([string]::IsNullOrWhiteSpace($OutputPath)) {
    $OutputPath = Join-Path $PSScriptRoot '..\artifacts\NeoIceChat.sbom.json'
}
$assets = Get-Content -LiteralPath $AssetsFile -Raw | ConvertFrom-Json
$components = foreach ($library in $assets.libraries.PSObject.Properties | Sort-Object Name) {
    $parts = $library.Name.Split('/', 2)
    if ($parts.Count -ne 2 -or $library.Value.type -ne 'package') { continue }
    [ordered]@{
        type = 'library'
        name = $parts[0]
        version = $parts[1]
        purl = "pkg:nuget/$($parts[0])@$($parts[1])"
    }
}
$sbom = [ordered]@{
    bomFormat = 'CycloneDX'
    specVersion = '1.5'
    serialNumber = 'urn:uuid:' + [Guid]::NewGuid()
    version = 1
    metadata = [ordered]@{
        timestamp = [DateTime]::UtcNow.ToString('o')
        component = [ordered]@{ type = 'application'; name = 'NeoIceChat'; version = $Version }
    }
    components = @($components)
}
New-Item -ItemType Directory -Path (Split-Path -Parent $OutputPath) -Force | Out-Null
$sbom | ConvertTo-Json -Depth 10 | Set-Content -LiteralPath $OutputPath -Encoding utf8
