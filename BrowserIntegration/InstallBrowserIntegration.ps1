param(
    [Parameter(Mandatory = $true)]
    [ValidatePattern('^[a-p]{32}$')]
    [string]$ExtensionId,

    [Parameter(Mandatory = $true)]
    [ValidateScript({ Test-Path $_ -PathType Leaf })]
    [string]$AppExePath,

    [Parameter(Mandatory = $true)]
    [ValidateScript({ Test-Path $_ -PathType Leaf })]
    [string]$HostExePath
)

$ErrorActionPreference = "Stop"
$hostDirectory = Split-Path -Parent (Resolve-Path $HostExePath)
$appFullPath = (Resolve-Path $AppExePath).Path
$hostFullPath = (Resolve-Path $HostExePath).Path
$manifestName = "com.el3almey.download_manager"
$manifestPath = Join-Path $hostDirectory "$manifestName.json"

Set-Content -LiteralPath (Join-Path $hostDirectory "app-path.txt") -Value $appFullPath -Encoding UTF8

$manifest = @{
    name = $manifestName
    description = "El3Almey Download Manager native messaging host"
    path = $hostFullPath
    type = "stdio"
    allowed_origins = @("chrome-extension://$ExtensionId/")
} | ConvertTo-Json -Depth 4

Set-Content -LiteralPath $manifestPath -Value $manifest -Encoding UTF8

$registryPaths = @(
    "HKCU:\Software\Google\Chrome\NativeMessagingHosts\$manifestName",
    "HKCU:\Software\Microsoft\Edge\NativeMessagingHosts\$manifestName"
)

foreach ($registryPath in $registryPaths) {
    New-Item -Path $registryPath -Force | Out-Null
    Set-Item -Path $registryPath -Value $manifestPath
}

Write-Host "Native messaging host registered for Chrome and Microsoft Edge."
Write-Host "Extension ID: $ExtensionId"
Write-Host "Host manifest: $manifestPath"
