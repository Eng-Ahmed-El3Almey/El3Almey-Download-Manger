# Chrome, Microsoft Edge, and Firefox Integration

This integration adds **Download Video** and **Download Playlist** actions to supported YouTube pages in Chrome, Microsoft Edge, and Firefox. The selected URL is sent to El3Almey Download Manager.

The browser action opens **Add Video** and resolves the link. It never starts a download automatically.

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
- The request opens **Add Video** and starts the normal link-resolution flow. The user still chooses settings and presses **Download**.
