# Chrome, Microsoft Edge, and Firefox Integration

This integration adds a **Quick Download** panel to supported YouTube pages in Chrome, Microsoft Edge, and Firefox. It can start a video or playlist download with a selected media type, format, and quality. The classic Add Video flow remains available from the panel.

Quick Download sends the selected settings to the desktop application, resolves the YouTube link, and adds the resulting task directly to **Downloads**. Advanced Options include subtitles, thumbnail embedding, chapters, playlist numbering, and playlist subfolders.

## 1. Build the native messaging host

From the repository root:

```powershell
dotnet publish .\BrowserIntegration\NativeHost\El3AlmeyBrowserHost.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

## 2. Load the browser extensions

### Chrome and Microsoft Edge

1. Open `chrome://extensions` or `edge://extensions`.
2. Enable **Developer mode**.
3. Choose **Load unpacked**.
4. Select `BrowserIntegration\Extension`.
5. Copy each browser's extension ID.

### Firefox

1. Open `about:debugging#/runtime/this-firefox`.
2. Choose **Load Temporary Add-on**.
3. Select `BrowserIntegration\FirefoxExtension\manifest.json`.

For regular Firefox installation, use the signed `.xpi` package produced by the Firefox Add-ons distribution workflow.

## 3. Register the native host

Run PowerShell and supply the Chrome and Edge extension IDs, application path, and published host path:

```powershell
.\BrowserIntegration\InstallBrowserIntegration.ps1 `
  -ChromeExtensionId "CHROME_EXTENSION_ID" `
  -EdgeExtensionId "EDGE_EXTENSION_ID" `
  -AppExePath "FULL_PATH_TO_El3AlmeyDownloadManager.exe" `
  -HostExePath "FULL_PATH_TO_El3AlmeyBrowserHost.exe"
```

The script registers native messaging manifests for Chrome, Edge, and Firefox under the current Windows user. Restart all browsers after registration.

## Behavior and safety

- Video requests are normalized to a single video URL; playlist parameters are removed.
- Playlist requests are normalized to the playlist URL; an individual video parameter is removed.
- The native host accepts only supported YouTube URLs and request types.
- The WPF application validates the request again before using it.
- If the application is already running, the request is forwarded to that instance and its window is activated.
- If the application is closed, normal startup tool verification runs first.
- Quick Download validates the selected media type, format, quality, and YouTube URL before queuing the task.
- Video quality uses the best available resolution at or below the requested quality. Playlist videos use the same target quality with per-video fallback.
- The classic Add Video action remains available and keeps the existing manual workflow.


## Windows Setup distribution

The Windows Setup build is maintained in [../Installer/README.md](../Installer/README.md). Setup can be built before store publication: it includes the desktop app, self-contained native messaging host, and extension files, but skips browser registration until both official Chrome and Edge extension IDs are supplied. The extension is not silently installed or sideloaded. After store publication, rebuild Setup with both permanent IDs to enable native messaging registration.

## Register from application Settings

After installing Windows Setup, open **Settings → Browser integration** in the desktop app. Load the unpacked extension from the installed `BrowserIntegration\Extension` folder in Chrome or Edge Developer mode, copy the extension ID shown by that browser, and use **Save & Connect** in the matching browser section. Each browser is registered independently. Use **Disconnect** to remove this app's registration. The extension must be installed and enabled before browser requests can reach the app.
