# El3Almey Download Manager — New Design

A Windows desktop media downloader built with C#, .NET 8, and WPF. This branch contains the refreshed application design and Chrome / Microsoft Edge browser integration.

## Features

- Video, audio, and playlist downloads powered by yt-dlp.
- Download queue, progress controls, history, and tracked playlists.
- Built-in YouTube browser and media player.
- Application settings, backup and restore, notifications, and error logging.
- Updated application visual design and navigation.
- Chrome and Microsoft Edge extensions for sending YouTube videos and playlists to the application.
- Native messaging host with single-instance forwarding, URL validation, and startup tool verification.

## Windows installer

The x64 Windows Setup build is documented in [Installer/README.md](Installer/README.md).

The installer publishes the WPF application and self-contained native messaging host, registers Chrome and Edge native messaging, then opens the official extension-store pages. The user installs each extension through the browser store. The final installer requires the permanent extension IDs assigned by the Chrome Web Store and Microsoft Edge Add-ons.

Build command (PowerShell from the repository root):

    .\Installer\Build-Release.ps1 -ChromeExtensionId "CHROME_STORE_ID" -EdgeExtensionId "EDGE_STORE_ID"

To build the publish folder before store IDs are available:

    .\Installer\Build-Release.ps1 -SkipInstaller

## Browser integration (Chrome and Edge)

The extension adds a Quick Download panel to YouTube. Choose video or audio, format, quality, and optional advanced settings, then send the task directly to El3Almey Download Manager. The classic Add Video workflow remains available.

For extension development and store packaging, see [BrowserIntegration/README.md](BrowserIntegration/README.md). End users should install the published extensions from the official browser stores; unpacked-extension / Developer mode steps are not part of the Setup flow.

## Build the application

Requirements: Windows 10/11 and the .NET 8 SDK.

    dotnet restore
    dotnet build

The application uses yt-dlp and the runtime tools configured by the project. Ensure the required tools are available before running the application.

## Repository

[Eng-Ahmed-El3Almey / El3Almey-Download-Manger](https://github.com/Eng-Ahmed-El3Almey/El3Almey-Download-Manger)

This branch targets Chrome and Microsoft Edge. It does not include Firefox support.
