# Chrome and Microsoft Edge Integration

This integration adds **Download Video** and **Download Playlist** buttons to supported YouTube pages and sends the selected URL to El3Almey Download Manager.

The browser action only opens **Add Video** and resolves the link. It never starts a download automatically.

## 1. Build the native messaging host

From the repository root:

```powershell
dotnet publish .\BrowserIntegration\NativeHost\El3AlmeyBrowserHost.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

The host executable is created under:

```
BrowserIntegration\NativeHost\bin\Release\net8.0\win-x64\publish\El3AlmeyBrowserHost.exe
```

## 2. Load the extension in Chrome and Edge

For each browser:

1. Open `chrome://extensions` or `edge://extensions`.
2. Enable **Developer mode**.
3. Choose **Load unpacked**.
4. Select the repository's `BrowserIntegration\Extension` folder.
5. Copy that browser's displayed extension ID.

Keep the extension folder in a stable location after loading it.

## 3. Register the native host

Open PowerShell and run the setup script, supplying both extension IDs and the full paths to the published host and the application executable:

```powershell
.\BrowserIntegration\InstallBrowserIntegration.ps1 `
  -ChromeExtensionId "CHROME_EXTENSION_ID" `
  -EdgeExtensionId "EDGE_EXTENSION_ID" `
  -AppExePath "I:\test\El3Almey-Download-Manger\bin\Debug\net8.0-windows10.0.17763.0\El3AlmeyDownloadManager.exe" `
  -HostExePath "I:\test\El3Almey-Download-Manger\BrowserIntegration\NativeHost\bin\Release\net8.0\win-x64\publish\El3AlmeyBrowserHost.exe"
```

Restart Chrome and Edge after registration.

## Behavior and safety

- Video requests are normalized to a single video URL; playlist parameters are removed.
- Playlist requests are normalized to the playlist URL; an individual video parameter is removed.
- The native host accepts only YouTube URLs and the two supported request types.
- The WPF application validates the request again before using it.
- If the application is already running, the request is forwarded to that instance and its window is activated.
- If the application is closed, normal startup tool verification runs first. The request is held until the main window opens.
- The request opens **Add Video** and starts the normal link-resolution flow. The user still chooses settings and presses **Download**.
