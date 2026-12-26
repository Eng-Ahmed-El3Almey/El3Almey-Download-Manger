# Chrome and Microsoft Edge Integration

The extension adds a Quick Download panel to YouTube. Choose video or audio, format, quality, and optional advanced settings, then send the task directly to El3Almey Download Manager. The classic Add Video workflow remains available.

## Build the native messaging host

Run from the repository root:

```powershell
dotnet publish .\BrowserIntegration\NativeHost\El3AlmeyBrowserHost.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

## Load the extension

1. Open `chrome://extensions` or `edge://extensions`.
2. Enable **Developer mode**.
3. Select **Load unpacked**.
4. Choose `BrowserIntegration\Extension`.
5. Copy the extension ID shown by the browser.

## Register native messaging

Run PowerShell from the repository root:

```powershell
.\BrowserIntegration\InstallBrowserIntegration.ps1 `
  -ChromeExtensionId "CHROME_EXTENSION_ID" `
  -EdgeExtensionId "EDGE_EXTENSION_ID" `
  -AppExePath "FULL_PATH_TO_El3AlmeyDownloadManager.exe" `
  -HostExePath "FULL_PATH_TO_El3AlmeyBrowserHost.exe"
```

If Edge is not installed, omit the optional `-EdgeExtensionId` argument. Restart Chrome and Edge after registration.

## Quick Download options

- Video: MP4 or MKV, from 144p up to 4320p when available.
- Audio: MP3 or M4A, from 128 to 320 kbps.
- Advanced playlist options: subtitles, thumbnail embedding, chapters, numbering, and playlist subfolders.
- Quick Download settings are remembered between uses.
- If the desktop app is closed, its normal startup checks run before the request is processed.


## Windows Setup distribution

The Windows Setup build is maintained in [../Installer/README.md](../Installer/README.md). Setup can be built before store publication: it includes the desktop app, self-contained native messaging host, and extension files, but skips browser registration until both official Chrome and Edge extension IDs are supplied. The extension is not silently installed or sideloaded. After store publication, rebuild Setup with both permanent IDs to enable native messaging registration.

## Register from application Settings

After installing Windows Setup, open **Settings → Browser integration** in the desktop app. Load the unpacked extension from the installed `BrowserIntegration\Extension` folder in Chrome or Edge Developer mode, copy the extension ID shown by that browser, and use **Save & Connect** in the matching browser section. Each browser is registered independently. Use **Disconnect** to remove this app's registration. The extension must be installed and enabled before browser requests can reach the app.
