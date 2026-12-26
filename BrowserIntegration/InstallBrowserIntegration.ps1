param(
    [Parameter(Mandatory = $false)]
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
$hasChromeId = -not [string]::IsNullOrWhiteSpace($ChromeExtensionId)
$hasEdgeId = -not [string]::IsNullOrWhiteSpace($EdgeExtensionId)
if ($hasChromeId -xor $hasEdgeId) {
    throw "Supply both ChromeExtensionId and EdgeExtensionId, or omit both to stage the native host without registering browsers."
}

$hostDirectory = Split-Path -Parent (Resolve-Path $HostExePath)
$appFullPath = (Resolve-Path $AppExePath).Path
$hostFullPath = (Resolve-Path $HostExePath).Path
$manifestName = "com.el3almey.download_manager"
[System.IO.File]::WriteAllText((Join-Path $hostDirectory "app-path.txt"), $appFullPath, [System.Text.UTF8Encoding]::new($false))

if (-not $hasChromeId) {
    Write-Host "No official Chrome and Edge extension IDs supplied. Native host files staged; browser registration skipped."
    exit 0
}

if ($ChromeExtensionId -eq $EdgeExtensionId) {
    throw "Chrome and Edge extension IDs must be different."
}

function Register-ChromiumNativeHost {
    param([string]$Browser, [string]$ExtensionId, [string]$RegistryPath)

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
Register-ChromiumNativeHost -Browser "edge" -ExtensionId $EdgeExtensionId -RegistryPath "HKCU:\Software\Microsoft\Edge\NativeMessagingHosts\$manifestName"
Write-Host "Chrome and Edge native messaging registration completed."
Write-Host "Native host folder: $hostDirectory"
