# Windows Setup Build

This folder builds the x64 Windows installer and prepares Chrome / Microsoft Edge native messaging integration.

## Prerequisites

- Windows 10 or 11 x64.
- .NET 8 SDK.
- Inno Setup 7.
- Published Chrome Web Store and Microsoft Edge Add-ons listings.
- The 32-character extension IDs assigned by those stores.

The final distributable Setup must use the real extension IDs assigned by both stores. Do not use placeholder or unpacked-extension IDs.

## Build

Run PowerShell from the repository root:

    .\Installer\Build-Release.ps1 -ChromeExtensionId "CHROME_WEB_STORE_EXTENSION_ID" -EdgeExtensionId "EDGE_ADDONS_EXTENSION_ID"

To publish and inspect the application files before store IDs are available:

    .\Installer\Build-Release.ps1 -SkipInstaller

The script publishes the WPF application and self-contained native messaging host, stages the integration scripts, creates separate Chrome and Edge extension ZIP packages, and compiles Setup when both official store IDs are supplied. The two ZIP files are currently identical because the extension uses the same Manifest V3 package for both Chromium browsers.

Output:

    artifacts\publish\win-x64\
    artifacts\setup\El3AlmeyDownloadManager-Setup-x64.exe

## Installer behavior

1. Installs the desktop application and native messaging host per Windows user without administrator elevation.
2. Registers the native messaging host for Chrome and Microsoft Edge using the official extension IDs.
3. Opens both official browser-store listing pages so the user can select Add to Chrome / Get.
4. Offers to launch the desktop application.
5. On uninstall, removes only native messaging registrations that point to this installation.

The browser extensions are installed by the browsers from their official stores. Setup does not enable Developer mode, sideload unpacked extensions, or silently bypass browser security.

## Store publishing checklist

- Upload the extension package from BrowserIntegration/Extension to both stores.
- Complete each store's privacy, permissions, support, and listing requirements.
- Record the permanent extension ID from each store.
- Verify each published extension can connect to the installed native messaging host.
- Build Setup with those exact IDs and test on a clean Windows account with Chrome and Edge.

Native messaging registration alone does not prove that an extension is installed. The first Quick Download request from each installed extension is the end-to-end connection test.


## Branch-specific notes

This installer build is intended for the Windows desktop application on this branch. It packages the Chrome and Microsoft Edge extension from `BrowserIntegration/Extension`. Existing branch-specific application features, including Thumbnail Embedder, are preserved.
