# El3Almey Download Manager — New Design

A Windows desktop media downloader built with C#, .NET 8, and WPF. This branch contains the refreshed application design and the Chrome / Microsoft Edge browser integration.

## Features

- Video, audio, and playlist downloads powered by yt-dlp.
- Download queue, progress controls, history, and tracked playlists.
- Built-in YouTube browser and media player.
- Application settings, backup and restore, notifications, and error logging.
- Updated application visual design and navigation.
- Chrome and Microsoft Edge extensions for sending YouTube videos and playlists to the application.
- Native messaging host with single-instance forwarding, URL validation, and startup tool verification.

## Browser integration (Chrome and Edge)

The browser extensions add **Download Video** and **Download Playlist** actions to supported YouTube pages. Selecting an action opens the application's **Add Video** screen and resolves the link. It does not start a download automatically; the user chooses the download options and presses **Download**.

### Build the native messaging host

Run from the repository root:

```powershell
dotnet publish .\BrowserIntegration\NativeHost\El3AlmeyBrowserHost.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

### Load the extensions

For Chrome, open `chrome://extensions`; for Edge, open `edge://extensions`. Enable **Developer mode**, choose **Load unpacked**, and select:

```
BrowserIntegration\Extension
```

Keep this folder in a stable location and copy the extension ID shown by each browser.

### Register native messaging

Run PowerShell as the current Windows user (no administrator elevation is normally required):

```powershell
.\BrowserIntegration\InstallBrowserIntegration.ps1 `
  -ChromeExtensionId "CHROME_EXTENSION_ID" `
  -EdgeExtensionId "EDGE_EXTENSION_ID" `
  -AppExePath "FULL_PATH_TO_El3AlmeyDownloadManager.exe" `
  -HostExePath "FULL_PATH_TO_El3AlmeyBrowserHost.exe"
```

Restart Chrome and Edge after registration. The setup script registers only the Chromium native messaging hosts in this branch.

## Build the application

Requirements: Windows 10/11 and the .NET 8 SDK.

```powershell
dotnet restore
dotnet build
```

The application uses yt-dlp and the runtime tools configured by the project. Ensure the required tools are available before running the application.

## Repository

[Eng-Ahmed-El3Almey / El3Almey-Download-Manger](https://github.com/Eng-Ahmed-El3Almey/El3Almey-Download-Manger)

> This branch intentionally does not include the Firefox extension. Firefox support is maintained separately in the `Firefox-Extension` branch.
