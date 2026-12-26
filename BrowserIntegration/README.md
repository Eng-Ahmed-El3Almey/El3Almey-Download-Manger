# Chrome and Microsoft Edge Integration

The extension adds a Quick Download panel to YouTube. Choose video or audio, format, quality, and optional advanced settings, then send the task directly to El3Almey Download Manager. The classic Add Video workflow remains available.

## Build the native messaging host

Run from the repository root:

    dotnet publish .\BrowserIntegration\NativeHost\El3AlmeyBrowserHost.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true

## Prepare the extension packages

The extension source is in BrowserIntegration/Extension. Build and validate the Chrome and Edge store submissions from this folder. Both stores assign permanent extension IDs; use the exact ID from each listing when building the Windows Setup.

Do not use an unpacked-extension ID in a public installer. Developer mode / Load unpacked is intended only for local extension development and testing.

## Build Windows Setup

See [../Installer/README.md](../Installer/README.md). The release script publishes the desktop application and self-contained native host, then Inno Setup creates the x64 installer. During installation it registers the native host for both official store IDs and opens both store listing pages.

## Quick Download options

- Video: MP4 or MKV, from 144p up to 4320p when available.
- Audio: MP3 or M4A, from 128 to 320 kbps.
- Advanced options: subtitles, thumbnail embedding, chapters, numbering, and playlist subfolders.
- Quick Download settings are remembered between uses.
- If the desktop app is closed, its normal startup checks run before the request is processed.

Native messaging registration does not prove that an extension is installed. The first request from each installed extension is the end-to-end connection test.

## Register from application Settings

After installing Windows Setup, open **Settings → Browser integration** in the desktop app. Load the unpacked extension from the installed `BrowserIntegration\Extension` folder in Chrome or Edge Developer mode, copy the extension ID shown by that browser, and use **Save & Connect** in the matching browser section. Each browser is registered independently. Use **Disconnect** to remove this app's registration. The extension must be installed and enabled before browser requests can reach the app.
