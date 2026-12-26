[CmdletBinding()]
param(
    [string]$ChromeExtensionId,
    [string]$EdgeExtensionId,
    [string]$Configuration = "Release",
    [switch]$SkipInstaller
)

$ErrorActionPreference = "Stop"
$repoRoot = Split-Path -Parent $PSScriptRoot
$project = Join-Path $repoRoot "El3AlmeyDownloadManager.csproj"
$hostProject = Join-Path $repoRoot "BrowserIntegration\NativeHost\El3AlmeyBrowserHost.csproj"
$publishDir = Join-Path $repoRoot "artifacts\publish\win-x64"
$hostPublishDir = Join-Path $repoRoot "artifacts\native-host"
$issFile = Join-Path $PSScriptRoot "El3AlmeyDownloadManager.iss"
$iscc = Join-Path $env:LOCALAPPDATA "Programs\Inno Setup 7\ISCC.exe"

function Assert-ExtensionId {
    param([string]$Value, [string]$Name)
    if ($Value -notmatch '^[a-p]{32}$') {
        throw "$Name must be the 32-character extension ID assigned by its official browser store."
    }
}

if (-not $SkipInstaller) {
    Assert-ExtensionId -Value $ChromeExtensionId -Name "ChromeExtensionId"
    Assert-ExtensionId -Value $EdgeExtensionId -Name "EdgeExtensionId"
    if (-not (Test-Path $iscc -PathType Leaf)) {
        throw "Inno Setup 7 compiler was not found at: $iscc"
    }
}

if (Test-Path $publishDir) { Remove-Item $publishDir -Recurse -Force }
if (Test-Path $hostPublishDir) { Remove-Item $hostPublishDir -Recurse -Force }
New-Item -ItemType Directory -Path $publishDir -Force | Out-Null
New-Item -ItemType Directory -Path $hostPublishDir -Force | Out-Null

Write-Host "Publishing El3Almey Download Manager..."
dotnet publish $project -c $Configuration -r win-x64 --self-contained true -p:PublishSingleFile=false -p:IncludeNativeLibrariesForSelfExtract=true -o $publishDir
if ($LASTEXITCODE -ne 0) { throw "Desktop application publish failed." }

Write-Host "Publishing the native messaging host..."
dotnet publish $hostProject -c $Configuration -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o $hostPublishDir
if ($LASTEXITCODE -ne 0) { throw "Native messaging host publish failed." }

$hostExe = Join-Path $hostPublishDir "El3AlmeyBrowserHost.exe"
if (-not (Test-Path $hostExe -PathType Leaf)) { throw "Published native messaging host executable was not found." }
Copy-Item $hostExe -Destination (Join-Path $publishDir "El3AlmeyBrowserHost.exe") -Force

$integrationDir = Join-Path $publishDir "BrowserIntegration"
New-Item -ItemType Directory -Path $integrationDir -Force | Out-Null
Copy-Item (Join-Path $repoRoot "BrowserIntegration\InstallBrowserIntegration.ps1") $integrationDir -Force
Copy-Item (Join-Path $PSScriptRoot "UninstallBrowserIntegration.ps1") $integrationDir -Force

$appExe = Join-Path $publishDir "El3AlmeyDownloadManager.exe"
if (-not (Test-Path $appExe -PathType Leaf)) { throw "Published desktop application executable was not found." }

Write-Host "Publish output: $publishDir"
if ($SkipInstaller) {
    Write-Host "Installer compilation skipped. Supply both official store extension IDs to build Setup."
    exit 0
}

Write-Host "Compiling Windows Setup..."
& $iscc "/DPublishDir=$publishDir" "/DRepoRoot=$repoRoot" "/DChromeExtensionId=$ChromeExtensionId" "/DEdgeExtensionId=$EdgeExtensionId" $issFile
if ($LASTEXITCODE -ne 0) { throw "Inno Setup compilation failed." }
Write-Host "Setup build completed."
