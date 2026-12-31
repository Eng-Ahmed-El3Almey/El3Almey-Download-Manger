using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using El3Almey.Services;
using El3Almey.Wpf.Services;
using El3Almey.Wpf.Views;

namespace El3Almey.Wpf;

public partial class App : Application
{
    private const string MutexName = "Local\\El3AlmeyDownloadManager.SingleInstance";
    private const string PipeName = "El3AlmeyDownloadManager.BrowserRequests";
    private Mutex? _instanceMutex;
    private bool _ownsMutex;
    private readonly object _requestLock = new();
    private BrowserRequest? _pendingBrowserRequest;

    protected override async void OnStartup(StartupEventArgs e)
    {
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
        base.OnStartup(e);

        var startupRequest = ParseStartupRequest(e.Args);
        _instanceMutex = new Mutex(true, MutexName, out _ownsMutex);
        if (!_ownsMutex)
        {
            if (startupRequest != null)
                await ForwardToRunningInstanceAsync(startupRequest);
            Shutdown();
            return;
        }

        Exit += (_, _) =>
        {
            try { _instanceMutex?.ReleaseMutex(); } catch { }
            _instanceMutex?.Dispose();
        };

        SettingsStore.Load();
        Loc.Apply(SettingsStore.Current.Language);
        ApplyTheme(SettingsStore.Current.AppearanceMode, SettingsStore.Current.AccentColorName);
        DwmWindowShadow.Register();

        if (startupRequest != null)
            SetPendingBrowserRequest(startupRequest);

        _ = ListenForBrowserRequestsAsync();

        ShutdownMode = ShutdownMode.OnLastWindowClose;
        var startupWindow = new StartupWindow();
        MainWindow = startupWindow;
        startupWindow.Show();
    }


    public static void ApplyTheme(string mode, string accentName)
    {
        if (Current == null) return;
        var palette = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Dark Red"] = "#C00000", ["Red"] = "#FF0000", ["Orange"] = "#FFC000",
            ["Yellow"] = "#FFFF00", ["Light Green"] = "#92D050", ["Green"] = "#00B050",
            ["Light Blue"] = "#00B0F0", ["Blue"] = "#0070C0", ["Dark Blue"] = "#002060",
            ["Purple"] = "#7030A0"
        };
        string accent = palette.TryGetValue(accentName, out var selected) ? selected : "#0070C0";
        bool light = string.Equals(mode, "Light", StringComparison.OrdinalIgnoreCase);
        var colors = light
            ? new Dictionary<string, string>
            {
                ["WindowBg"] = "#F3F6FC", ["SidebarBg"] = "#E8EEF8", ["CardBg"] = "#FFFFFF",
                ["InputBg"] = "#F7F9FD", ["CardBorder"] = "#D5DEEC", ["SelectedBg"] = "#DCEAFF",
                ["SelectedCardBg"] = "#EAF2FF", ["Primary"] = accent, ["TextMain"] = "#17243A",
                ["TextMuted"] = "#66758D", ["Danger"] = "#C62828", ["Success"] = "#16834A"
            }
            : new Dictionary<string, string>
            {
                ["WindowBg"] = "#0A1225", ["SidebarBg"] = "#0B1530", ["CardBg"] = "#0E1A35",
                ["InputBg"] = "#0B1630", ["CardBorder"] = "#1C2F55", ["SelectedBg"] = "#16336B",
                ["SelectedCardBg"] = "#10285A", ["Primary"] = "#1F7BFF", ["TextMain"] = "#EAF0FB",
                ["TextMuted"] = "#8DA0C3", ["Danger"] = "#FF4D5E", ["Success"] = "#2FD27A"
            };
        foreach (var item in colors)
            if (Current.Resources[item.Key] is SolidColorBrush brush && !brush.IsFrozen)
                brush.Color = (Color)ColorConverter.ConvertFromString(item.Value);
    }

    public void ProcessPendingBrowserRequest()
    {
        BrowserRequest? request;
        lock (_requestLock)
        {
            request = _pendingBrowserRequest;
            _pendingBrowserRequest = null;
        }

        if (request == null) return;
        if (this.MainWindow is global::El3Almey.Wpf.MainWindow main)
            DispatchBrowserRequest(main, request);
        else
            SetPendingBrowserRequest(request);
    }

    private void SetPendingBrowserRequest(BrowserRequest request)
    {
        lock (_requestLock) _pendingBrowserRequest = request;
    }

    private async Task ListenForBrowserRequestsAsync()
    {
        while (!Dispatcher.HasShutdownStarted && !Dispatcher.HasShutdownFinished)
        {
            try
            {
                await using var pipe = new NamedPipeServerStream(
                    PipeName, PipeDirection.In, 1, PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous);
                await pipe.WaitForConnectionAsync();
                using var reader = new StreamReader(pipe, Encoding.UTF8, false, 1024, leaveOpen: true);
                string? line = await reader.ReadLineAsync();
                if (TryParseRequest(line, out var request))
                {
                    await Dispatcher.InvokeAsync(() =>
                    {
                        if (this.MainWindow is global::El3Almey.Wpf.MainWindow main)
                            DispatchBrowserRequest(main, request);
                        else
                            SetPendingBrowserRequest(request);
                    });
                }
            }
            catch (ObjectDisposedException) { return; }
            catch (IOException) { await Task.Delay(150); }
            catch (Exception ex) { LogException("Browser request listener", ex); await Task.Delay(500); }
        }
    }

    private static async Task ForwardToRunningInstanceAsync(BrowserRequest request)
    {
        string json = JsonSerializer.Serialize(request);
        for (int attempt = 0; attempt < 20; attempt++)
        {
            try
            {
                await using var pipe = new NamedPipeClientStream(".", PipeName, PipeDirection.Out, PipeOptions.Asynchronous);
                await pipe.ConnectAsync(250);
                await using var writer = new StreamWriter(pipe, new UTF8Encoding(false), 1024, leaveOpen: true);
                await writer.WriteLineAsync(json);
                await writer.FlushAsync();
                return;
            }
            catch (TimeoutException) { await Task.Delay(100); }
            catch (IOException) { await Task.Delay(100); }
        }
    }

    private static BrowserRequest? ParseStartupRequest(string[] args)
    {
        string? url = null;
        string mode = "video";
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "--browser-request" && i + 1 < args.Length)
            {
                try
                {
                    string json = Encoding.UTF8.GetString(Convert.FromBase64String(args[++i]));
                    return TryParseRequest(json, out var quickRequest) ? quickRequest : null;
                }
                catch { return null; }
            }
            if (args[i] == "--browser-url" && i + 1 < args.Length) url = args[++i];
            else if (args[i] == "--browser-mode" && i + 1 < args.Length) mode = args[++i];
        }

        return TryNormalizeRequest(url, mode, out var request) ? request : null;
    }

    private static bool TryParseRequest(string? json, out BrowserRequest request)
    {
        request = new BrowserRequest("", "");
        try
        {
            var parsed = JsonSerializer.Deserialize<BrowserRequest>(json ?? "",
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            if (parsed == null || !TryNormalizeRequest(parsed.Url, parsed.Mode, out var normalized))
                return false;
            request = parsed with { Url = normalized.Url };
            return !request.Quick ||
                ((request.MediaType == "video" &&
                  (request.Format is "MP4" or "MKV") &&
                  request.Quality is 144 or 240 or 360 or 480 or 720 or 1080 or 1440 or 2160 or 4320) ||
                 (request.MediaType == "audio" &&
                  (request.Format is "MP3" or "M4A") &&
                  request.Quality is 128 or 192 or 256 or 320));
        }
        catch { return false; }
    }

    private static void DispatchBrowserRequest(global::El3Almey.Wpf.MainWindow main, BrowserRequest request)
    {
        if (!request.Quick)
        {
            main.HandleBrowserRequest(request.Url, request.Mode == "playlist");
            return;
        }

        main.HandleQuickDownloadRequest(
            request.Url, request.Mode == "playlist", request.MediaType, request.Format,
            request.Quality, request.OutputFolder, request.IncludeSubtitles,
            request.IncludeThumbnail, request.IncludeChapters,
            request.NumberPlaylistItems, request.CreatePlaylistSubfolder);
    }

    private static bool TryNormalizeRequest(string? value, string? mode, out BrowserRequest request)
    {
        request = new BrowserRequest("", "");
        if (string.IsNullOrWhiteSpace(value) || mode is not ("video" or "playlist") ||
            !Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
            uri.Scheme is not ("http" or "https"))
            return false;

        string host = uri.Host.ToLowerInvariant();
        if (host != "youtube.com" && host != "www.youtube.com" &&
            host != "m.youtube.com" && host != "youtu.be")
            return false;

        
        if (mode == "playlist")
        {
            if (!uri.AbsolutePath.Equals("/watch", StringComparison.OrdinalIgnoreCase) &&
                !uri.AbsolutePath.Equals("/playlist", StringComparison.OrdinalIgnoreCase))
                return false;
            string list = GetQueryValue(uri, "list");
            if (list.Length < 5 || list.Length > 128 ||
                list.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '-' && c != '_'))
                return false;
            request = new BrowserRequest("https://www.youtube.com/playlist?list=" + Uri.EscapeDataString(list), mode);
            return true;
        }

        string videoId = "";
        if (host == "youtu.be") videoId = uri.AbsolutePath.Trim('/');
        else if (uri.AbsolutePath.Equals("/watch", StringComparison.OrdinalIgnoreCase)) videoId = GetQueryValue(uri, "v");
        else if (uri.AbsolutePath.StartsWith("/shorts/", StringComparison.OrdinalIgnoreCase) ||
                 uri.AbsolutePath.StartsWith("/live/", StringComparison.OrdinalIgnoreCase))
            videoId = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries).LastOrDefault() ?? "";

        if (videoId.Length is < 6 or > 20 ||
            videoId.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '-' && c != '_'))
            return false;

        request = new BrowserRequest("https://www.youtube.com/watch?v=" + Uri.EscapeDataString(videoId), mode);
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
            catch { return ""; }
        }
        return "";
    }

    private sealed record BrowserRequest(
        string Url,
        string Mode,
        bool Quick = false,
        string MediaType = "video",
        string Format = "MP4",
        int Quality = 1080,
        string? OutputFolder = null,
        bool IncludeSubtitles = false,
        bool IncludeThumbnail = false,
        bool IncludeChapters = false,
        bool NumberPlaylistItems = false,
        bool CreatePlaylistSubfolder = false);

    private static string CrashLogPath => Path.Combine(SettingsStore.DataDir, "crash.log");

    private static void LogException(string source, Exception? exception)
    {
        try
        {
            Directory.CreateDirectory(SettingsStore.DataDir);
            File.AppendAllText(CrashLogPath,
                $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] {source}{Environment.NewLine}" +
                (exception?.ToString() ?? "No exception details available") + Environment.NewLine +
                new string('-', 80) + Environment.NewLine, Encoding.UTF8);
        }
        catch { }
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        LogException("WPF Dispatcher unhandled exception", e.Exception);
    }

    private static void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        LogException($"AppDomain unhandled exception (terminating={e.IsTerminating})", e.ExceptionObject as Exception);
    }

    private static void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        LogException("Unobserved task exception", e.Exception);
    }
}
