using System.Diagnostics;
using System.Text;
using System.Text.Json;

internal static class Program
{
    private const int MaxMessageBytes = 1024 * 1024;

    private static readonly string LogDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "El3AlmeyDownloadManager",
        "Logs");

    private static readonly string LogPath = Path.Combine(LogDirectory, "BrowserNativeHost.log");

    private static async Task<int> Main()
    {
        try
        {
            while (true)
            {
                Stream input = Console.OpenStandardInput();
                byte[] header = new byte[4];
                int first = await input.ReadAsync(header.AsMemory(0, 1));
                if (first == 0) return 0;
                await input.ReadExactlyAsync(header.AsMemory(1, 3));

                int length = BitConverter.ToInt32(header, 0);
                if (length <= 0 || length > MaxMessageBytes)
                {
                    Log($"Rejected native message with invalid length: {length}.");
                    return 3;
                }

                byte[] payload = new byte[length];
                await input.ReadExactlyAsync(payload);
                using var document = JsonDocument.Parse(payload);
                var root = document.RootElement;

                string action = root.GetProperty("action").GetString() ?? "";
                if (action == "heartbeat")
                {
                    string browser = root.TryGetProperty("browser", out var browserValue)
                        ? browserValue.GetString() ?? ""
                        : "";
                    if (browser is not ("chrome" or "edge"))
                    {
                        await WriteResponseAsync(false, "Unsupported browser.");
                        continue;
                    }

                    if (IsApplicationRunning())
                    {
                        string heartbeatDirectory = Path.Combine(
                            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                            "El3AlmeyDownloadManager",
                            "BrowserConnections");
                        Directory.CreateDirectory(heartbeatDirectory);
                        string heartbeatPath = Path.Combine(heartbeatDirectory, $"{browser}.heartbeat");
                        await File.WriteAllTextAsync(heartbeatPath, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString());
                        await WriteResponseAsync(true, "Connected");
                    }
                    else
                    {
                        await WriteResponseAsync(false, "El3Almey Download Manager is not running.");
                    }
                    continue;
                }

                string rawUrl = root.GetProperty("url").GetString() ?? "";
                bool quick = root.TryGetProperty("quick", out var quickValue) && quickValue.ValueKind == JsonValueKind.True;
                string mediaType = root.TryGetProperty("mediaType", out var mediaTypeValue) ? mediaTypeValue.GetString() ?? "video" : "video";
                string format = root.TryGetProperty("format", out var formatValue) ? formatValue.GetString() ?? "MP4" : "MP4";
                int quality = root.TryGetProperty("quality", out var qualityValue) && qualityValue.TryGetInt32(out int parsedQuality) ? parsedQuality : 1080;
                string? outputFolder = root.TryGetProperty("outputFolder", out var outputFolderValue) ? outputFolderValue.GetString() : null;
                bool includeSubtitles = root.TryGetProperty("includeSubtitles", out var subtitlesValue) && subtitlesValue.ValueKind == JsonValueKind.True;
                bool includeThumbnail = root.TryGetProperty("includeThumbnail", out var thumbnailValue) && thumbnailValue.ValueKind == JsonValueKind.True;
                bool includeChapters = root.TryGetProperty("includeChapters", out var chaptersValue) && chaptersValue.ValueKind == JsonValueKind.True;
                bool numberPlaylistItems = root.TryGetProperty("numberPlaylistItems", out var numberingValue) && numberingValue.ValueKind == JsonValueKind.True;
                bool createPlaylistSubfolder = root.TryGetProperty("createPlaylistSubfolder", out var subfolderValue) && subfolderValue.ValueKind == JsonValueKind.True;
                Log($"Received request. Action: {action}; Quick: {quick}; URL: {rawUrl}");

                bool invalidQuickRequest = quick &&
                    (
                        mediaType is not ("video" or "audio") ||
                        (mediaType == "video" &&
                            (
                                format is not ("MP4" or "MKV") ||
                                quality is not (144 or 240 or 360 or 480 or 720 or 1080 or 1440 or 2160 or 4320)
                            )
                        ) ||
                        (mediaType == "audio" &&
                            (
                                format is not ("MP3" or "M4A") ||
                                quality is not (128 or 192 or 256 or 320)
                            )
                        )
                    );

                if (!TryNormalizeYouTubeUrl(rawUrl, action, out string normalizedUrl) || invalidQuickRequest)
                {
                    Log("Request rejected because the action or YouTube URL is invalid.");
                    await WriteResponseAsync(false, "Only supported YouTube video and playlist links are accepted.");
                    continue;
                }

                string baseDirectory = AppContext.BaseDirectory;
                string appPathFile = Path.Combine(baseDirectory, "app-path.txt");
                if (!File.Exists(appPathFile))
                {
                    Log($"Application path file was not found: {appPathFile}");
                    await WriteResponseAsync(false, "The Download Manager application path is not configured.");
                    continue;
                }

                string appPath = File.ReadAllText(appPathFile).Trim();
                if (string.IsNullOrWhiteSpace(appPath) || !File.Exists(appPath))
                {
                    Log($"Application executable was not found. Configured path: {appPath}");
                    await WriteResponseAsync(false, "The Download Manager executable could not be found.");
                    continue;
                }

                string? workingDirectory = Path.GetDirectoryName(appPath);
                if (string.IsNullOrWhiteSpace(workingDirectory) || !Directory.Exists(workingDirectory))
                {
                    Log($"Application working directory is invalid: {workingDirectory}");
                    await WriteResponseAsync(false, "The Download Manager application folder could not be found.");
                    continue;
                }

                var start = new ProcessStartInfo(appPath)
                {
                    UseShellExecute = false,
                    WorkingDirectory = workingDirectory
                };

                if (quick)
                {
                    var request = new
                    {
                        Url = normalizedUrl,
                        Mode = action,
                        Quick = true,
                        MediaType = mediaType,
                        Format = format,
                        Quality = quality,
                        OutputFolder = outputFolder,
                        IncludeSubtitles = includeSubtitles,
                        IncludeThumbnail = includeThumbnail,
                        IncludeChapters = includeChapters,
                        NumberPlaylistItems = numberPlaylistItems,
                        CreatePlaylistSubfolder = createPlaylistSubfolder
                    };
                    string requestJson = JsonSerializer.Serialize(request);
                    start.ArgumentList.Add("--browser-request");
                    start.ArgumentList.Add(Convert.ToBase64String(Encoding.UTF8.GetBytes(requestJson)));
                }
                else
                {
                    start.ArgumentList.Add("--browser-url");
                    start.ArgumentList.Add(normalizedUrl);
                    start.ArgumentList.Add("--browser-mode");
                    start.ArgumentList.Add(action);
                }

                Process? process = Process.Start(start);
                if (process is null)
                {
                    Log("Process.Start returned null; the application was not launched.");
                    await WriteResponseAsync(false, "Windows could not start El3Almey Download Manager.");
                    continue;
                }

                Log($"Application started. PID: {process.Id}; Working directory: {workingDirectory}");
                process.Dispose();
                await WriteResponseAsync(true, "Request sent. Check El3Almey Download Manager.");
            }
        }
        catch (Exception exception)
        {
            Log($"Fatal native host error: {exception}");
            return 1;
        }
    }

    private static bool IsApplicationRunning()
    {
        try
        {
            string appPathFile = Path.Combine(AppContext.BaseDirectory, "app-path.txt");
            if (!File.Exists(appPathFile)) return false;
            string appPath = File.ReadAllText(appPathFile).Trim();
            if (string.IsNullOrWhiteSpace(appPath)) return false;

            string processName = Path.GetFileNameWithoutExtension(appPath);
            foreach (Process process in Process.GetProcessesByName(processName))
            {
                using (process)
                {
                    try
                    {
                        if (string.Equals(process.MainModule?.FileName, appPath, StringComparison.OrdinalIgnoreCase))
                            return true;
                    }
                    catch
                    {
                        // Ignore processes that Windows does not allow this process to inspect.
                    }
                }
            }
        }
        catch (Exception exception)
        {
            Log($"Could not verify application process: {exception.Message}");
        }

        return false;
    }

    private static void Log(string message)
    {
        try
        {
            Directory.CreateDirectory(LogDirectory);
            File.AppendAllText(
                LogPath,
                $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] {message}{Environment.NewLine}",
                Encoding.UTF8);
        }
        catch
        {
            // Logging must never interfere with the native messaging protocol.
        }
    }

    private static bool TryNormalizeYouTubeUrl(string value, string action, out string normalized)
    {
        normalized = "";
        if (action is not ("video" or "playlist") ||
            !Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
            uri.Scheme is not ("http" or "https"))
            return false;

        string host = uri.Host.ToLowerInvariant();
        if (host != "youtube.com" && host != "www.youtube.com" &&
            host != "m.youtube.com" && host != "youtu.be" && host != "www.youtu.be")
            return false;

        string id = "";
        if (host.EndsWith("youtu.be", StringComparison.Ordinal))
            id = uri.AbsolutePath.Trim('/');
        else if (uri.AbsolutePath.Equals("/watch", StringComparison.OrdinalIgnoreCase))
            id = GetQueryValue(uri, "v");
        else if (uri.AbsolutePath.StartsWith("/shorts/", StringComparison.OrdinalIgnoreCase) ||
                 uri.AbsolutePath.StartsWith("/live/", StringComparison.OrdinalIgnoreCase))
            id = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries).LastOrDefault() ?? "";

        if (action == "video")
        {
            if (id.Length is < 6 or > 20 || id.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '-' && c != '_'))
                return false;
            normalized = "https://www.youtube.com/watch?v=" + Uri.EscapeDataString(id);
            return true;
        }

        if (!uri.AbsolutePath.Equals("/watch", StringComparison.OrdinalIgnoreCase) &&
            !uri.AbsolutePath.Equals("/playlist", StringComparison.OrdinalIgnoreCase))
            return false;

        string list = GetQueryValue(uri, "list");
        if (list.Length < 5 || list.Length > 128 || list.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not '-' and not '_'))
            return false;

        normalized = "https://www.youtube.com/playlist?list=" + Uri.EscapeDataString(list);
        return true;
    }

    private static string GetQueryValue(Uri uri, string key)
    {
        foreach (string part in uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            string[] pair = part.Split('=', 2);
            try
            {
                string name = Uri.UnescapeDataString(pair[0].Replace('+', ' '));
                if (!name.Equals(key, StringComparison.OrdinalIgnoreCase)) continue;
                return pair.Length > 1
                    ? Uri.UnescapeDataString(pair[1].Replace('+', ' '))
                    : "";
            }
            catch
            {
                return "";
            }
        }

        return "";
    }

    private static async Task WriteResponseAsync(bool ok, string message)
    {
        byte[] body = JsonSerializer.SerializeToUtf8Bytes(new { ok, message });
        byte[] header = BitConverter.GetBytes(body.Length);
        Stream output = Console.OpenStandardOutput();
        await output.WriteAsync(header);
        await output.WriteAsync(body);
        await output.FlushAsync();
    }
}
