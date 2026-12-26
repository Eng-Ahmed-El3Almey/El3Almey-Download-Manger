# El3Almey Download Manager — Firefox Extension

A Windows desktop media downloader built with C#, .NET 8, and WPF. This branch contains the refreshed application design, Chrome and Microsoft Edge integration, and the Firefox extension.

## Application features

- Video, audio, and playlist downloads powered by yt-dlp.
- Download queue, progress controls, history, and tracked playlists.
- Built-in YouTube browser and media player.
- Settings, backup and restore, notifications, and error logging.
- Refreshed application design and navigation.
- Browser actions in Chrome, Microsoft Edge, and Firefox for sending YouTube videos and playlists to the application.
- Native messaging host with URL validation, single-instance forwarding, and startup tool verification.

## Browser integration

On supported YouTube pages, the extensions provide **Download Video** and **Download Playlist** actions. Selecting an action opens **Add Video** in the application and resolves the link. It does not start downloading automatically; the user selects the desired options and presses **Download**.

### Build the native messaging host

From the repository root:

```powershell
dotnet publish .\BrowserIntegration\NativeHost\El3AlmeyBrowserHost.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

### Chrome and Microsoft Edge

For Chrome, open `chrome://extensions`; for Edge, open `edge://extensions`. Enable **Developer mode**, choose **Load unpacked**, and select `BrowserIntegration\Extension`. Copy the extension ID shown by each browser.

### Firefox

1. Open `about:debugging#/runtime/this-firefox`.
2. Choose **Load Temporary Add-on** and select `BrowserIntegration\FirefoxExtension\manifest.json` for local testing.
3. For normal installation, use the signed `.xpi` package from the Firefox Add-ons distribution workflow.

The Firefox manifest declares the required `websiteActivity` permission for the extension's YouTube page integration.

### Register native messaging

Run PowerShell as the Windows user who will use the application:

```powershell
.\BrowserIntegration\InstallBrowserIntegration.ps1 `
  -ChromeExtensionId "CHROME_EXTENSION_ID" `
  -EdgeExtensionId "EDGE_EXTENSION_ID" `
  -AppExePath "FULL_PATH_TO_El3AlmeyDownloadManager.exe" `
  -HostExePath "FULL_PATH_TO_El3AlmeyBrowserHost.exe"
```

The installer registers native messaging for Chrome, Edge, and Firefox. Restart all three browsers after registration.

## Build the application

Requirements: Windows 10/11 and the .NET 8 SDK.

```powershell
dotnet restore
dotnet build
```

The application also relies on yt-dlp and the runtime tools configured by the project. Ensure those tools are available before testing downloads.

## Repository

[Eng-Ahmed-El3Almey / El3Almey-Download-Manger](https://github.com/Eng-Ahmed-El3Almey/El3Almey-Download-Manger)


## Windows Setup (Chrome and Microsoft Edge)

This branch includes the reusable x64 Windows installer build. See [Installer/README.md](Installer/README.md) for prerequisites and build instructions.

Build from PowerShell at the repository root:

    .\Installer\Build-Release.ps1 -ChromeExtensionId "CHROME_STORE_ID" -EdgeExtensionId "EDGE_STORE_ID"

To publish the application and prepare the Chrome / Edge store ZIP packages before the official IDs are available:

    .\Installer\Build-Release.ps1 -SkipInstaller

The script publishes the WPF app and self-contained native messaging host, creates separate Chrome and Edge extension ZIPs under `artifacts\store`, and compiles Setup when both permanent store IDs are provided. Setup registers native messaging and opens the official store pages; the user installs each extension through its browser.
