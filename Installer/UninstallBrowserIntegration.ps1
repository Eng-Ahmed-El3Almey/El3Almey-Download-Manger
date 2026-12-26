$ErrorActionPreference = "Stop"
$installDirectory = [System.IO.Path]::GetFullPath((Split-Path -Parent $PSScriptRoot)).TrimEnd([System.IO.Path]::DirectorySeparatorChar) + [System.IO.Path]::DirectorySeparatorChar
$manifestName = "com.el3almey.download_manager"
$registrations = @(
    "HKCU:\Software\Google\Chrome\NativeMessagingHosts\$manifestName",
    "HKCU:\Software\Microsoft\Edge\NativeMessagingHosts\$manifestName"
)

foreach ($registration in $registrations) {
    if (Test-Path $registration) {
        $manifestPath = (Get-Item $registration).GetValue("")
        if ($manifestPath -and [System.IO.Path]::GetFullPath($manifestPath).StartsWith([System.IO.Path]::GetFullPath($installDirectory), [System.StringComparison]::OrdinalIgnoreCase)) {
            Remove-Item $registration -Force
        }
    }
}

foreach ($browser in @("chrome", "edge")) {
    $manifest = Join-Path $installDirectory "$manifestName-$browser.json"
    if (Test-Path $manifest) { Remove-Item $manifest -Force }
}

$appPathFile = Join-Path $installDirectory "app-path.txt"
if (Test-Path $appPathFile) { Remove-Item $appPathFile -Force }
