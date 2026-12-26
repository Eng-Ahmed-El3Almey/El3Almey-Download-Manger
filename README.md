# El3Almey Download Manager

A Windows desktop application for downloading and organizing video, audio, and playlists. Built with C#, .NET 8, WPF, yt-dlp, and WebView2.

## Main application features

- Video and audio downloads with available quality and format selection.
- Playlist downloads, queue management, progress, pause/resume, and download history.
- Tracked playlists with checks for newly added videos.
- Built-in YouTube browser and media player.
- Settings, backup and restore, notifications, keyboard shortcuts, and error logging.
- Startup verification for required external tools.

## Chrome and Microsoft Edge integration

This branch includes browser extensions for Google Chrome and Microsoft Edge. On supported YouTube pages, the extension adds **Download Video** and **Download Playlist** actions.

Selecting an action opens **Add Video** in El3Almey Download Manager and resolves the selected link. The extension does not start a download automatically; choose the desired options in the application and press **Download**.

### Build the native messaging host

From the repository root:

```powershell
dotnet publish .\BrowserIntegration\NativeHost\El3AlmeyBrowserHost.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

### Load the extension

- Chrome: open `chrome://extensions`.
- Microsoft Edge: open `edge://extensions`.

Enable **Developer mode**, select **Load unpacked**, and choose `BrowserIntegration\Extension`. Keep the folder in a stable location and copy the extension ID shown by each browser.

### Register the native host

Run PowerShell as the Windows user who will use the application:

```powershell
.\BrowserIntegration\InstallBrowserIntegration.ps1 `
  -ChromeExtensionId "CHROME_EXTENSION_ID" `
  -EdgeExtensionId "EDGE_EXTENSION_ID" `
  -AppExePath "FULL_PATH_TO_El3AlmeyDownloadManager.exe" `
  -HostExePath "FULL_PATH_TO_El3AlmeyBrowserHost.exe"
```

Restart Chrome and Edge after registration. The native host validates YouTube requests and forwards them to the running application, or starts the application and waits for startup verification when it is closed.

## Build

Requirements: Windows 10/11 and the .NET 8 SDK.

```powershell
dotnet restore
dotnet build
```

The application also relies on yt-dlp and the runtime tools configured by the project. Ensure those tools are installed and can run before testing downloads.

## Repository

[Eng-Ahmed-El3Almey / El3Almey-Download-Manger](https://github.com/Eng-Ahmed-El3Almey/El3Almey-Download-Manger)

## Thumbnail Embedder

This branch additionally includes the **Thumbnail Embedder** screen and workflow for embedding YouTube thumbnails into supported downloaded media files while preserving the source filenames. The feature is maintained here alongside the regular download, playlist, and tracking workflows.

## Branch contents

`ThumbnailEmbedder` includes the Thumbnail Embedder feature plus the Chrome and Edge browser integration described above. It does not include Firefox support or the New-Design branch's refreshed application design.



## Windows Setup (Chrome and Microsoft Edge)

This branch includes the reusable x64 Windows installer build. See [Installer/README.md](Installer/README.md) for prerequisites and build instructions.

Build from PowerShell at the repository root:

    .\Installer\Build-Release.ps1 -ChromeExtensionId "CHROME_STORE_ID" -EdgeExtensionId "EDGE_STORE_ID"

To publish the application and prepare the Chrome / Edge store ZIP packages before the official IDs are available:

    .\Installer\Build-Release.ps1 -SkipInstaller

The script publishes the WPF app and self-contained native messaging host, creates separate Chrome and Edge extension ZIPs under `artifacts\store`, and compiles Setup when both permanent store IDs are provided. Setup registers native messaging and opens the official store pages; the user installs each extension through its browser.
