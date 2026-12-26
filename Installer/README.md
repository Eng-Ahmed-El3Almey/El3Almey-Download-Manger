# Windows Setup Build

Build the x64 Windows installer before browser extensions are published. Official store IDs are optional.

## Prerequisites

- Windows 10 or 11 x64.
- .NET 8 SDK.
- Inno Setup 7 installed at the standard per-user location.

## Build Setup now (without publishing extensions)

Run PowerShell from the repository root:

    .\Installer\Build-Release.ps1

This publishes the WPF application and self-contained native messaging host, stages the Chrome/Edge extension files inside the installation package, creates separate extension ZIP packages, and compiles Windows Setup without registering the native host in either browser.

Output:

    artifacts\publish\win-x64\
    artifacts\store\El3Almey-Chrome-Extension.zip
    artifacts\store\El3Almey-Edge-Extension.zip
    artifacts\setup\El3AlmeyDownloadManager-Setup-x64.exe

## Enable browser registration later

After both extensions have official store IDs, run:

    .\Installer\Build-Release.ps1 -ChromeExtensionId "CHROME_WEB_STORE_EXTENSION_ID" -EdgeExtensionId "EDGE_ADDONS_EXTENSION_ID"

The installer will then register native messaging for Chrome and Edge and offer to open their store listings. Both IDs must be valid, distinct 32-character Chromium extension IDs. Supplying only one ID is not allowed.

## Installer behavior without store IDs

1. Installs the desktop application and self-contained native messaging host per Windows user.
2. Includes the extension files under the installed BrowserIntegration\Extension folder for later use.
3. Does not create browser native-messaging registry entries or claim that Quick Download is connected.
4. Offers to launch the desktop application.
5. On uninstall, removes only native-messaging registrations that point to this installation.

The extension is not automatically installed. Loading it unpacked requires the browser's Developer mode and is intended for local testing only. For public distribution, publish through the official stores first.

## Branch-specific notes

This installer packages the application and the Chrome/Edge extension located in this branch. Existing branch-specific application features are preserved. The Thumbnail Embedder feature remains part of this branch.

## Configure unpacked browser extensions from Settings

When Setup is built without store IDs, the installed app still includes the native messaging host and extension files. After installing the unpacked extension in Chrome or Edge, open **Settings → Browser integration**, enter that browser's extension ID, and select **Save & Connect**. This creates the per-user native-messaging registration from inside the app; it does not install the extension. Chrome and Edge can be connected or disconnected independently.
