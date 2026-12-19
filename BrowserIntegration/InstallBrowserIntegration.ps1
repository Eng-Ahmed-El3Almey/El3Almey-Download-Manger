param(
    [Parameter(Mandatory = $true)]
    [ValidatePattern('^[a-p]{32}$')]
    [string]$ChromeExtensionId,

    [Parameter(Mandatory = $false)]
    [ValidatePattern('^[a-p]{32}$')]
    [string]$EdgeExtensionId,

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
$firefoxExtensionId = "el3almey-download-manager@el3almey.com"

[System.IO.File]::WriteAllText((Join-Path $hostDirectory "app-path.txt"), $appFullPath, [System.Text.UTF8Encoding]::new($false))

function Register-ChromiumNativeHost {
    param(
        [string]$Browser,
        [string]$ExtensionId,
        [string]$RegistryPath
    )

    $manifestPath = Join-Path $hostDirectory "$manifestName-$Browser.json"
    $manifest = @{
        name = $manifestName
        description = "El3Almey Download Manager native messaging host"
        path = $hostFullPath
        type = "stdio"
        allowed_origins = @("chrome-extension://$ExtensionId/")
    } | ConvertTo-Json -Depth 4

    [System.IO.File]::WriteAllText($manifestPath, $manifest, [System.Text.UTF8Encoding]::new($false))
    New-Item -Path $RegistryPath -Force | Out-Null
    Set-Item -Path $RegistryPath -Value $manifestPath
    Write-Host "$Browser native host registered for extension $ExtensionId"
}

Register-ChromiumNativeHost -Browser "chrome" -ExtensionId $ChromeExtensionId -RegistryPath "HKCU:\Software\Google\Chrome\NativeMessagingHosts\$manifestName"

if (-not [string]::IsNullOrWhiteSpace($EdgeExtensionId)) {
    Register-ChromiumNativeHost -Browser "edge" -ExtensionId $EdgeExtensionId -RegistryPath "HKCU:\Software\Microsoft\Edge\NativeMessagingHosts\$manifestName"
}

$firefoxManifestPath = Join-Path $hostDirectory "$manifestName-firefox.json"
$firefoxManifest = @{
    name = $manifestName
    description = "El3Almey Download Manager native messaging host"
    path = $hostFullPath
    type = "stdio"
    allowed_extensions = @($firefoxExtensionId)
} | ConvertTo-Json -Depth 4

[System.IO.File]::WriteAllText($firefoxManifestPath, $firefoxManifest, [System.Text.UTF8Encoding]::new($false))
$firefoxRegistryPath = "HKCU:\Software\Mozilla\NativeMessagingHosts\$manifestName"
New-Item -Path $firefoxRegistryPath -Force | Out-Null
Set-Item -Path $firefoxRegistryPath -Value $firefoxManifestPath
Write-Host "Firefox native host registered for extension $firefoxExtensionId"

Write-Host "Browser integration registration completed."
Write-Host "Native host folder: $hostDirectory"
