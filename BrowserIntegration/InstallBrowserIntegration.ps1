param(
    [Parameter(Mandatory = $true)]
    [ValidatePattern('^[a-p]{32}$')]
    [string]$ChromeExtensionId,

    [Parameter(Mandatory = $true)]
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

Set-Content -LiteralPath (Join-Path $hostDirectory "app-path.txt") -Value $appFullPath -Encoding UTF8

function Register-NativeHost {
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

    Set-Content -LiteralPath $manifestPath -Value $manifest -Encoding UTF8
    New-Item -Path $RegistryPath -Force | Out-Null
    Set-Item -Path $RegistryPath -Value $manifestPath
    Write-Host "$Browser native host registered for extension $ExtensionId"
}

Register-NativeHost -Browser "chrome" -ExtensionId $ChromeExtensionId -RegistryPath "HKCU:\Software\Google\Chrome\NativeMessagingHosts\$manifestName"
Register-NativeHost -Browser "edge" -ExtensionId $EdgeExtensionId -RegistryPath "HKCU:\Software\Microsoft\Edge\NativeMessagingHosts\$manifestName"

Write-Host "Browser integration installed for Chrome and Microsoft Edge."
Write-Host "Native host folder: $hostDirectory"
