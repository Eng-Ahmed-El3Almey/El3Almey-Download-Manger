using System.IO;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Media;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using El3Almey.Services;
using El3Almey.ViewModels;
using El3Almey.Wpf.Views;

namespace El3Almey.Wpf;

public partial class MainWindow : Window
{
    readonly DownloadManager _manager = new();
    readonly DownloadsViewModel _downloads;
    readonly AddVideoViewModel _add;
    readonly HistoryViewModel _history;
    readonly TrackedPlaylistViewModel _tracking;
    readonly SettingsViewModel _settings = new();
    readonly DispatcherTimer _trackingAutoCheckTimer = new();

    readonly AddVideoView _addView;
    readonly DownloadsView _downloadsView;
    readonly HistoryView _historyView;
    readonly TrackingPlaylistView _trackingView;
    readonly ThumbnailEmbedderView _thumbnailEmbedderView;
    readonly SettingsView _settingsView;
    readonly BrowserIntegrationView _browserIntegrationView;
    readonly ErrorLogView _errorLogView;
    readonly ShortcutsView _shortcutsView;
    readonly BackupTransferWindow _backupView;
    readonly YouTubeBrowserView _youtubeView;
    readonly MediaPlayerView _mediaPlayerView;

    public MainWindow()
    {
        InitializeComponent();
        WindowsToastNotifications.Initialize();
        FlowDirection = Loc.Language == "ar" ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;

        _downloads = new DownloadsViewModel(_manager) { CopyText = t => { try { Clipboard.SetText(t); } catch { } } };
        _add = new AddVideoViewModel(_manager)
        {
            Done = ShowDownloads,
            PickFolder = PickFolder,
            DuplicateFilePrompt = title =>
            {
                var dialog = new DuplicateFileDialog(title, Loc.Language == "ar") { Owner = this };
                return dialog.ShowDialog() == true ? dialog.DownloadWithNewName
                    : dialog.DialogResult == false ? false : null;
            },
            PlaylistLinkPrompt = playlistTitle =>
            {
                var dialog = new PlaylistLinkDialog(playlistTitle, Loc.Language == "ar") { Owner = this };
                return dialog.ShowDialog() == true ? dialog.DownloadPlaylist
                    : dialog.DialogResult == false ? false : null;
            }
        };
        _tracking = new TrackedPlaylistViewModel(_manager);
        _downloads.TrackPlaylistRequested = item =>
        {
            var added = _tracking.AddFromDownload(item, _manager.Items);
            if (added) ShowTrackingPlaylist();
            else ThemedMessageDialog.Show(this, "Tracking Playlist",
                "This playlist is already being tracked or its playlist link is unavailable.");
        };

        _trackingAutoCheckTimer.Tick += (_, _) =>
        {
            if (!_tracking.IsChecking && _tracking.Playlists.Count > 0)
                _tracking.CheckAllCommand.Execute(null);
        };
        SettingsStore.Changed += ConfigureTrackingAutoCheck;
        ConfigureTrackingAutoCheck();
        _history = new HistoryViewModel(_manager)
        {
            Confirm = msg => new ClearHistoryDialog(msg, Loc.Language == "ar") { Owner = this }.ShowDialog() == true,
            TrackPlaylistRequested = record =>
            {
                if (string.IsNullOrWhiteSpace(record.Url))
                {
                    var dialog = new PlaylistUrlDialog(record.Title) { Owner = this };
                    if (dialog.ShowDialog() != true) return;
                    record.Url = dialog.PlaylistUrl;
                }
                _tracking.Add(record);
                ShowTrackingPlaylist();
            }
        };
        _settings.PickFolder = PickFolder;
        _settings.PickFile = () =>
        {
            var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "ffmpeg.exe|ffmpeg.exe|*.exe|*.exe" };
            return dlg.ShowDialog(this) == true ? dlg.FileName : null;
        };

        DataContext = _downloads;
        _addView = new AddVideoView { DataContext = _add };
        _downloadsView = new DownloadsView { DataContext = _downloads };
        _historyView = new HistoryView { DataContext = _history };
        _trackingView = new TrackingPlaylistView { DataContext = _tracking };
        _thumbnailEmbedderView = new ThumbnailEmbedderView();
        _settingsView = new SettingsView { DataContext = _settings };
        _browserIntegrationView = new BrowserIntegrationView { DataContext = _settings };
        _errorLogView = new ErrorLogView();
        _shortcutsView = new ShortcutsView();
        _backupView = new BackupTransferWindow(_manager, RestartAfterRestore);
        _youtubeView = new YouTubeBrowserView();
        _youtubeView.DownloadRequested += YouTubeDownloadRequested;
        _youtubeView.FullScreenChanged += SetBrowserFullScreen;
        _mediaPlayerView = new MediaPlayerView();
        _mediaPlayerView.FullScreenChanged += SetBrowserFullScreen;

        ShowYouTube();                     // open the built-in YouTube browser first
        Closing += MainWindow_Closing;
        _manager.DownloadCompleted += Manager_DownloadCompleted;
        _manager.AllDownloadsFinished += Manager_AllDownloadsFinished;
        _manager.Pump();
    }

    public async Task FactoryResetAsync()
    {
        bool arabic = Loc.Language == "ar";
        var answer = MessageBox.Show(this,
            arabic
                ? "سيتم حذف إعدادات البرنامج وسجل التنزيلات والتتبع والسجلات وربط المتصفحات، وإرجاع البرنامج لحالة أول تشغيل.\n\nملفات الفيديو والصوت التي تم تنزيلها لن يتم حذفها.\n\nهل تريد المتابعة؟"
                : "This will erase application settings, Downloads, History, tracked playlists, logs, and browser integration, then restore first-run defaults.\n\nYour downloaded video and audio files will NOT be deleted.\n\nDo you want to continue?",
            "Factory Reset", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
        if (answer != MessageBoxResult.Yes) return;
        try
        {
            _trackingAutoCheckTimer.Stop();
            await _manager.PauseAndWaitForIdleAsync();
            _manager.Save();
            try { BrowserIntegrationService.Disconnect("chrome"); } catch { }
            try { BrowserIntegrationService.Disconnect("edge"); } catch { }
            string dataDirectory = SettingsStore.DataDir;
            string localDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "El3AlmeyDownloadManager");
            string executable = Environment.ProcessPath ?? throw new InvalidOperationException("The application executable path could not be determined.");
            string logsDirectory = Path.Combine(localDirectory, "Logs");
            string browserConnectionsDirectory = Path.Combine(localDirectory, "BrowserConnections");
            string command = "timeout /t 3 /nobreak >nul & " +
                "if exist \"" + dataDirectory + "\" rmdir /s /q \"" + dataDirectory + "\" & " +
                "if exist \"" + logsDirectory + "\" rmdir /s /q \"" + logsDirectory + "\" & " +
                "if exist \"" + browserConnectionsDirectory + "\" rmdir /s /q \"" + browserConnectionsDirectory + "\" & " +
                "start \"\" \"" + executable + "\"";
            Process.Start(new ProcessStartInfo { FileName = "cmd.exe", Arguments = "/c " + command, CreateNoWindow = true, UseShellExecute = false, WindowStyle = ProcessWindowStyle.Hidden });
            _restartingForRestore = true;
            Application.Current.Shutdown();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, (arabic ? "تعذرت إعادة ضبط البرنامج: " : "Factory Reset could not be completed: ") + ex.Message,
                "Factory Reset", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void ConfigureTrackingAutoCheck()
    {
        _trackingAutoCheckTimer.Stop();
        var settings = SettingsStore.Current;
        if (!settings.AutoCheckTrackedPlaylists) return;

        int minutes = Math.Clamp(settings.TrackingPlaylistCheckIntervalMinutes, 5, 1440);
        _trackingAutoCheckTimer.Interval = TimeSpan.FromMinutes(minutes);
        _trackingAutoCheckTimer.Start();
    }

    private bool _browserFullScreen;
    private WindowState _preBrowserFullScreenState;
    private Rect _preBrowserFullScreenBounds;
    private bool _preBrowserFullScreenTopmost;
    private ResizeMode _preBrowserFullScreenResizeMode;

    private bool _allowCloseAfterConfirmation;
    private bool _closeConfirmationOpen;
    private bool _restartingForRestore;

    private void MainWindow_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (_restartingForRestore) return;
        if (_allowCloseAfterConfirmation) { _trackingAutoCheckTimer.Stop(); SettingsStore.Changed -= ConfigureTrackingAutoCheck; _manager.Shutdown(); return; }
        bool hasActiveDownloads = _manager.Items.Any(item => item.Status is DownloadStatus.Downloading or DownloadStatus.Queued);
        if (!hasActiveDownloads) { _trackingAutoCheckTimer.Stop(); SettingsStore.Changed -= ConfigureTrackingAutoCheck; _manager.Shutdown(); return; }
        e.Cancel = true;
        if (_closeConfirmationOpen) return;
        bool arabic = Loc.Language == "ar";
        CloseConfirmTitle.Text = arabic ? "التنزيلات ما زالت تعمل" : "Downloads are still active";
        CloseConfirmMessage.Text = arabic
            ? "يوجد تنزيلات جارية أو في قائمة الانتظار. هل تريد إيقاف التنزيلات وحفظ حالتها وإغلاق البرنامج؟"
            : "There are active or queued downloads. Do you want to stop them, save their state, and close the application?";
        CloseConfirmCancelButton.Content = arabic ? "لا، رجوع" : "No, Go Back";
        CloseConfirmYesButton.Content = arabic ? "نعم، إغلاق" : "Yes, Close";
        CloseConfirmOverlay.Visibility = Visibility.Visible;
        _closeConfirmationOpen = true;
    }

    private void CloseConfirmCancel_Click(object sender, RoutedEventArgs e)
    {
        CloseConfirmOverlay.Visibility = Visibility.Collapsed;
        _closeConfirmationOpen = false;
        ShowDownloads();
    }

    private void CloseConfirmYes_Click(object sender, RoutedEventArgs e)
    {
        CloseConfirmOverlay.Visibility = Visibility.Collapsed;
        _closeConfirmationOpen = false;
        _allowCloseAfterConfirmation = true;
        _manager.Shutdown();
        Close();
    }

    string? PickFolder()
    {
        var dlg = new Microsoft.Win32.OpenFolderDialog();
        return dlg.ShowDialog(this) == true ? dlg.FolderName : null;
    }

    void Navigate(System.Windows.Controls.UserControl v, System.Windows.Controls.RadioButton nav, bool search)
    {
        nav.IsChecked = true;
        SearchBox.Visibility = search ? Visibility.Visible : Visibility.Collapsed;

        // Fade each page in to make navigation feel smooth without rebuilding the view.
        Host.BeginAnimation(UIElement.OpacityProperty, null);
        Host.Opacity = 0;
        Host.Content = v;
        Host.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        });
    }

    void ShowYouTube() => Navigate(_youtubeView, NavYouTube, false);
    void ShowMediaPlayer() => Navigate(_mediaPlayerView, NavMediaPlayer, false);
    void ShowAdd() => Navigate(_addView, NavAdd, false);

    private void SetBrowserFullScreen(bool isFullScreen)
    {
        if (_browserFullScreen == isFullScreen) return;
        _browserFullScreen = isFullScreen;

        if (isFullScreen)
        {
            _preBrowserFullScreenState = WindowState;
            _preBrowserFullScreenBounds = RestoreBounds;
            _preBrowserFullScreenTopmost = Topmost;
            _preBrowserFullScreenResizeMode = ResizeMode;

            // Chrome's fullscreen player covers the complete monitor, including the taskbar.
            // A normal WPF maximized window is restricted to the work area by WndProc.
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            IntPtr monitor = MonitorFromWindow(hwnd, 2 /* MONITOR_DEFAULTTONEAREST */);
            if (monitor != IntPtr.Zero)
            {
                var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
                if (GetMonitorInfo(monitor, ref info))
                {
                    WindowState = WindowState.Normal;
                    ResizeMode = ResizeMode.NoResize;
                    Topmost = true;
                    Left = info.rcMonitor.left;
                    Top = info.rcMonitor.top;
                    Width = info.rcMonitor.right - info.rcMonitor.left;
                    Height = info.rcMonitor.bottom - info.rcMonitor.top;
                }
            }
        }
        else
        {
            Topmost = _preBrowserFullScreenTopmost;
            ResizeMode = _preBrowserFullScreenResizeMode;
            WindowState = WindowState.Normal;
            Left = _preBrowserFullScreenBounds.Left;
            Top = _preBrowserFullScreenBounds.Top;
            Width = _preBrowserFullScreenBounds.Width;
            Height = _preBrowserFullScreenBounds.Height;
            WindowState = _preBrowserFullScreenState;
        }

        // Hide the app shell so the embedded YouTube player owns the whole display.
        TitleBar.Visibility = isFullScreen ? Visibility.Collapsed : Visibility.Visible;
        Root.RowDefinitions[0].Height = new GridLength(isFullScreen ? 0 : 46);
        SidebarPanel.Visibility = isFullScreen ? Visibility.Collapsed : Visibility.Visible;
        BodyGrid.ColumnDefinitions[0].Width = new GridLength(isFullScreen ? 0 : 220);
        Host.Margin = isFullScreen ? new Thickness(0) : new Thickness(24, 18, 20, 18);
    }

    public void HandleBrowserRequest(string url, bool playlist)
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(new Action(() => HandleBrowserRequest(url, playlist)));
            return;
        }

        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        ShowAdd();
        Activate();
        Topmost = true;
        Topmost = false;
        _ = _add.LoadExternalUrlAsync(url, playlist);
    }

    public void HandleQuickDownloadRequest(
        string url,
        bool playlist,
        string mediaType,
        string format,
        int quality,
        string? outputFolder = null,
        bool includeSubtitles = false,
        bool includeThumbnail = false,
        bool includeChapters = false,
        bool numberPlaylistItems = false,
        bool createPlaylistSubfolder = false)
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(new Action(() => HandleQuickDownloadRequest(
                url, playlist, mediaType, format, quality, outputFolder,
                includeSubtitles, includeThumbnail, includeChapters,
                numberPlaylistItems, createPlaylistSubfolder)));
            return;
        }

        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;

        // Show the Add Video page immediately so the user can see the request being resolved.
        ShowAdd();
        Activate();
        Topmost = true;
        Topmost = false;

        LogQuickDownload($"Request received. Mode: {(playlist ? "playlist" : "video")}; Media: {mediaType}; Format: {format}; Quality: {quality}; URL: {url}");
        _ = StartQuickDownloadRequestAsync(
            url, playlist, mediaType, format, quality, outputFolder,
            includeSubtitles, includeThumbnail, includeChapters,
            numberPlaylistItems, createPlaylistSubfolder);
    }

    private async Task StartQuickDownloadRequestAsync(
        string url,
        bool playlist,
        string mediaType,
        string format,
        int quality,
        string? outputFolder,
        bool includeSubtitles,
        bool includeThumbnail,
        bool includeChapters,
        bool numberPlaylistItems,
        bool createPlaylistSubfolder)
    {
        try
        {
            LogQuickDownload("Resolving the requested YouTube URL.");
            bool started = await _add.StartQuickDownloadAsync(
                url, playlist, mediaType, format, quality, outputFolder,
                includeSubtitles, includeThumbnail, includeChapters,
                numberPlaylistItems, createPlaylistSubfolder);

            if (started)
            {
                LogQuickDownload("The request was added to the download queue.");
                return;
            }

            string detail = !string.IsNullOrWhiteSpace(_add.ErrorText)
                ? _add.ErrorText
                : $"The request was not queued. State: {_add.State}; Content available: {_add.HasContent}.";
            LogQuickDownload("The request was not queued. " + detail);
            ShowAdd();
            ThemedMessageDialog.Show(this, "Quick Download",
                "The download could not be started.\n\n" + detail);
        }
        catch (Exception ex)
        {
            LogQuickDownload("Quick Download failed with an exception: " + ex);
            ShowAdd();
            ThemedMessageDialog.Show(this, "Quick Download",
                "An error occurred while starting the download.\n\n" + ex.Message);
        }
    }

    private static void LogQuickDownload(string message)
    {
        try
        {
            string directory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "El3AlmeyDownloadManager", "Logs");
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, "BrowserQuickDownload.log");
            File.AppendAllText(path,
                $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] {message}{Environment.NewLine}");
        }
        catch { }
    }

    private async void YouTubeDownloadRequested(string url)
    {
        if (YouTubeBrowserView.IsChannelUrl(url))
        {
            _youtubeView.SetDownloadBusy(true, "Scanning channel...");
            try
            {
                var channel = await YtDlpService.GetChannelMetadataAsync(
                    url,
                    maxPlaylists: 1000,
                    maxEntriesPerCollection: 10000,
                    ct: CancellationToken.None,
                    progress: status => _youtubeView.SetDownloadBusy(true, status));

                _youtubeView.SetDownloadBusy(false);
                var dialog = new ChannelDownloadDialog(channel) { Owner = this };
                if (dialog.ShowDialog() != true) return;

                var items = BuildChannelDownloadItems(
                    channel,
                    dialog.IncludePlaylists,
                    dialog.IncludeShorts,
                    dialog.IncludeVideos);

                if (items.Count == 0)
                {
                    ThemedMessageDialog.Show(this, "Channel Download",
                        "There are no new items to add. The selected content may already exist in the destination folders.",
                        ThemedDialogKind.Information);
                    return;
                }

                _manager.Add(items, startNow: true, respectAutoStart: false);
                ShowDownloads();
                Activate();
            }
            catch (OperationCanceledException)
            {
                // The channel scan was cancelled.
            }
            catch (Exception ex)
            {
                ThemedMessageDialog.Show(this, "Channel Download",
                    "The channel could not be scanned.\n\n" + ex.Message,
                    ThemedDialogKind.Error);
            }
            finally
            {
                _youtubeView.SetDownloadBusy(false);
            }

            return;
        }

        _add.Url = url;
        ShowAdd();
        _add.GetVideoCommand.Execute(null);
    }

    private List<DownloadItem> BuildChannelDownloadItems(
        YtDlpService.ChannelMetadata channel,
        bool includePlaylists,
        bool includeShorts,
        bool includeVideos)
    {
        var settings = SettingsStore.Current;
        bool isAudio = settings.DefaultIsAudio;
        int height = Math.Clamp(settings.DefaultVideoHeight, 144, 4320);
        int kbps = Math.Clamp(settings.DefaultAudioKbps, 64, 320);
        string format = isAudio ? "MP3" : "MP4";

        string downloadRoot = isAudio ? settings.AudioDownloadFolder : settings.DownloadFolder;
        if (string.IsNullOrWhiteSpace(downloadRoot))
            downloadRoot = isAudio ? WindowsLibraryPaths.AudioFolder : WindowsLibraryPaths.VideoFolder;

        string channelName = Fmt.Sanitize(string.IsNullOrWhiteSpace(channel.Title)
            ? "YouTube Channel" : channel.Title);
        if (string.IsNullOrWhiteSpace(channelName)) channelName = "YouTube Channel";

        string channelFolder = Path.Combine(downloadRoot, channelName);
        string playlistsFolder = Path.Combine(channelFolder, "Playlists");
        string shortsFolder = Path.Combine(channelFolder, "Shorts");
        string videosFolder = Path.Combine(channelFolder, "Videos");

        Directory.CreateDirectory(channelFolder);
        Directory.CreateDirectory(playlistsFolder);
        Directory.CreateDirectory(shortsFolder);
        Directory.CreateDirectory(videosFolder);

        var result = new List<DownloadItem>();

        if (includePlaylists)
        {
            var usedPlaylistFolders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var playlist in channel.Playlists)
            {
                string playlistTitle = string.IsNullOrWhiteSpace(playlist.Title)
                    ? "Playlist" : playlist.Title;
                string playlistFolderName = GetUniqueChannelFolderName(
                    playlistsFolder, playlistTitle, usedPlaylistFolders);
                string playlistFolder = Path.Combine(playlistsFolder, playlistFolderName);
                Directory.CreateDirectory(playlistFolder);

                string groupId = Guid.NewGuid().ToString("N");
                var playlistItems = new List<DownloadItem>();
                var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                foreach (var entry in playlist.Entries)
                {
                    if (string.IsNullOrWhiteSpace(entry.Id)) continue;

                    string title = string.IsNullOrWhiteSpace(entry.Title)
                        ? "Video " + entry.Id : entry.Title;
                    string safeName = Fmt.Sanitize(title);
                    if (string.IsNullOrWhiteSpace(safeName)) safeName = "Video";

                    string fileBaseName = GetUniqueChannelFileName(safeName, usedNames);
                    if (HasExistingChannelMedia(playlistFolder, fileBaseName)) continue;

                    var item = CreateChannelDownloadItem(
                        entry, playlistFolder, fileBaseName, settings, isAudio, height, kbps, format);

                    if (IsChannelItemAlreadyQueued(item)) continue;
                    item.PlaylistGroupId = groupId;
                    item.PlaylistUrl = playlist.Url;
                    item.PlaylistTitle = playlistTitle;
                    playlistItems.Add(item);
                }

                for (int i = 0; i < playlistItems.Count; i++)
                {
                    playlistItems[i].PlaylistIndex = i + 1;
                    playlistItems[i].PlaylistCount = playlistItems.Count;
                }

                result.AddRange(playlistItems);
            }
        }

        if (includeShorts)
            AddChannelIndividualItems(channel.Shorts, shortsFolder, result,
                settings, isAudio, height, kbps, format);

        if (includeVideos && channel.CanDownloadStandaloneVideos)
            AddChannelIndividualItems(channel.Videos, videosFolder, result,
                settings, isAudio, height, kbps, format);

        return result;
    }

    private void AddChannelIndividualItems(
        IEnumerable<YtDlpService.PlaylistEntryMetadata> entries,
        string outputFolder,
        List<DownloadItem> result,
        AppSettings settings,
        bool isAudio,
        int height,
        int kbps,
        string format)
    {
        var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in entries)
        {
            if (string.IsNullOrWhiteSpace(entry.Id)) continue;

            string title = string.IsNullOrWhiteSpace(entry.Title)
                ? "Video " + entry.Id : entry.Title;
            string safeName = Fmt.Sanitize(title);
            if (string.IsNullOrWhiteSpace(safeName)) safeName = "Video";

            string fileBaseName = GetUniqueChannelFileName(safeName, usedNames);
            if (HasExistingChannelMedia(outputFolder, fileBaseName)) continue;
            var item = CreateChannelDownloadItem(
                entry, outputFolder, fileBaseName, settings, isAudio, height, kbps, format);

            if (!IsChannelItemAlreadyQueued(item))
                result.Add(item);
        }
    }

    private static DownloadItem CreateChannelDownloadItem(
        YtDlpService.PlaylistEntryMetadata entry,
        string outputFolder,
        string fileBaseName,
        AppSettings settings,
        bool isAudio,
        int height,
        int kbps,
        string format)
    {
        string title = string.IsNullOrWhiteSpace(entry.Title)
            ? "Video " + entry.Id : entry.Title;

        return new DownloadItem
        {
            VideoId = entry.Id,
            Url = "https://www.youtube.com/watch?v=" + Uri.EscapeDataString(entry.Id),
            Title = title,
            Thumbnail = string.IsNullOrWhiteSpace(entry.Thumbnail)
                ? YouTubeService.Thumb(entry.Id, "mqdefault") : entry.Thumbnail,
            IsAudio = isAudio,
            IsSubtitleOnly = false,
            Height = height,
            Kbps = kbps,
            Format = format,
            Duration = entry.Duration,
            AudioTrackLanguage = "default",
            SubtitleTrackLanguage = "none",
            SubtitleFormats = "SRT",
            AddThumbnail = !isAudio && settings.AddThumbnailToVideo,
            IncludeChapters = !isAudio && settings.IncludeChaptersByDefault,
            OutputFolder = outputFolder,
            FileBaseName = fileBaseName,
            Details = isAudio ? $"{format} • {kbps}kbps" : $"{format} • {height}p"
        };
    }

    private bool IsChannelItemAlreadyQueued(DownloadItem item)
    {
        string targetFolder;
        try { targetFolder = Path.GetFullPath(item.OutputFolder); }
        catch { return false; }

        foreach (var existing in _manager.Items)
        {
            if (!existing.VideoId.Equals(item.VideoId, StringComparison.OrdinalIgnoreCase)
                || string.IsNullOrWhiteSpace(existing.OutputFolder))
                continue;

            string existingFolder;
            try { existingFolder = Path.GetFullPath(existing.OutputFolder); }
            catch { continue; }

            if (!string.Equals(existingFolder, targetFolder, StringComparison.OrdinalIgnoreCase))
                continue;

            if (existing.Status is DownloadStatus.Queued
                or DownloadStatus.Downloading
                or DownloadStatus.Paused)
                return true;

            if (existing.Status == DownloadStatus.Completed
                && !string.IsNullOrWhiteSpace(existing.FilePath)
                && File.Exists(existing.FilePath))
                return true;
        }

        return false;
    }

    private static bool HasExistingChannelMedia(string folder, string fileBaseName)
    {
        if (!Directory.Exists(folder)) return false;
        string[] extensions = { ".mp4", ".mkv", ".webm", ".mp3", ".m4a", ".opus", ".aac" };
        return extensions.Any(extension =>
            File.Exists(Path.Combine(folder, fileBaseName + extension)));
    }

    private static string GetUniqueChannelFileName(string safeName, HashSet<string> usedNames)
    {
        string candidate = safeName;
        int suffix = 2;
        while (!usedNames.Add(candidate))
            candidate = $"{safeName} ({suffix++})";
        return candidate;
    }

    private static string GetUniqueChannelFolderName(
        string parentFolder, string title, HashSet<string> usedNames)
    {
        string safeName = Fmt.Sanitize(title);
        if (string.IsNullOrWhiteSpace(safeName)) safeName = "Playlist";

        string candidate = safeName;
        int suffix = 2;
        while (!usedNames.Add(candidate))
            candidate = $"{safeName} ({suffix++})";

        return candidate;
    }
    void ShowDownloads() { _downloads.Refresh(); SearchBox.DataContext = _downloads; Navigate(_downloadsView, NavDownloads, true); }
    void ShowHistory() { _history.Refresh(); Navigate(_historyView, NavHistory, false); }
    void ShowTrackingPlaylist() { _tracking.Reload(); SearchBox.DataContext = _tracking; Navigate(_trackingView, NavTrackingPlaylist, true); }
    void ShowThumbnailEmbedder() => Navigate(_thumbnailEmbedderView, NavThumbnailEmbedder, false);
    void ShowSettings() => Navigate(_settingsView, NavSettings, false);
    void ShowBrowserIntegration() => Navigate(_browserIntegrationView, NavBrowserIntegration, false);
    void ShowErrors() { _errorLogView.Refresh(); Navigate(_errorLogView, NavErrors, false); }
    void ShowShortcuts() => Navigate(_shortcutsView, NavShortcuts, false);
    void ShowBackup() => Navigate(_backupView, NavBackup, false);

    void Manager_DownloadCompleted(DownloadItem item)
    {
        var settings = SettingsStore.Current;
        string title = item.IsPlaylist
            ? (Loc.Language == "ar" ? "اكتمل تحميل قائمة التشغيل" : "Playlist download finished")
            : (Loc.Language == "ar" ? "اكتمل التنزيل" : "Download completed");
        string message = item.IsPlaylist
            ? (Loc.Language == "ar"
                ? $"اكتمل {item.PlaylistCompletedCount} من {item.PlaylistCount} فيديو. فشل {item.PlaylistFailedCount}."
                : $"{item.PlaylistCompletedCount} of {item.PlaylistCount} videos completed. {item.PlaylistFailedCount} failed.")
            : item.Title;

        Dispatcher.BeginInvoke(new Action(() =>
        {
            if (settings.PlaySoundNotification)
            {
                try { System.Media.SystemSounds.Asterisk.Play(); } catch { }
            }

            if (settings.ShowDownloadCompletedNotification)
                WindowsToastNotifications.Show(title, message, item.FilePath, item.OutputFolder);
        }));
    }

    void Manager_AllDownloadsFinished()
    {
        if (!SettingsStore.Current.SleepWhenDownloadsFinish) return;

        Dispatcher.BeginInvoke(new Action(() =>
        {
            // Give the completion toast time to be seen before Windows enters Sleep.
            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(7) };
            timer.Tick += (_, _) =>
            {
                timer.Stop();
                if (SettingsStore.Current.SleepWhenDownloadsFinish && _manager.AreAllDownloadsFinished)
                    SetSuspendState(false, false, false);
            };
            timer.Start();
        }));
    }

    [DllImport("PowrProf.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool SetSuspendState(bool hibernate, bool forceCritical, bool disableWakeEvent);

    void NavYouTube_Click(object s, RoutedEventArgs e) => ShowYouTube();
    void NavMediaPlayer_Click(object s, RoutedEventArgs e) => ShowMediaPlayer();
    void NavAdd_Click(object s, RoutedEventArgs e) => ShowAdd();
    void NavDownloads_Click(object s, RoutedEventArgs e) => ShowDownloads();
    void NavHistory_Click(object s, RoutedEventArgs e) => ShowHistory();
    void NavTrackingPlaylist_Click(object s, RoutedEventArgs e) => ShowTrackingPlaylist();
    void NavThumbnailEmbedder_Click(object s, RoutedEventArgs e) => ShowThumbnailEmbedder();
    void NavSettings_Click(object s, RoutedEventArgs e) => ShowSettings();
    void NavBrowserIntegration_Click(object s, RoutedEventArgs e) => ShowBrowserIntegration();
    void NavErrors_Click(object s, RoutedEventArgs e) => ShowErrors();
    void NavShortcuts_Click(object s, RoutedEventArgs e) => ShowShortcuts();

    void NavBackup_Click(object s, RoutedEventArgs e) => ShowBackup();

    void RestartAfterRestore()
    {
        _restartingForRestore = true;
        var executable = Environment.ProcessPath;
        if (!string.IsNullOrWhiteSpace(executable))
            Process.Start(new ProcessStartInfo(executable) { UseShellExecute = true });
        Application.Current.Shutdown();
    }

    private void MainWindow_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        var modifiers = Keyboard.Modifiers;
        // WPF reports Alt+letter combinations as Key.System; read the actual key.
        var pressedKey = e.Key == Key.System ? e.SystemKey : e.Key;

        // Ctrl+Tab / Ctrl+Shift+Tab: cycle through the main pages.
        if (e.Key == Key.Tab && modifiers.HasFlag(ModifierKeys.Control)
            && (modifiers & ~(ModifierKeys.Control | ModifierKeys.Shift)) == ModifierKeys.None)
        {
            e.Handled = true;
            bool reverse = modifiers.HasFlag(ModifierKeys.Shift);
            var pages = new Action[] { ShowYouTube, ShowMediaPlayer, ShowAdd, ShowDownloads, ShowHistory, ShowTrackingPlaylist, ShowThumbnailEmbedder, ShowErrors, ShowSettings, ShowShortcuts, ShowBackup };
            int current = NavYouTube.IsChecked == true ? 0
                : NavMediaPlayer.IsChecked == true ? 1
                : NavAdd.IsChecked == true ? 2
                : NavDownloads.IsChecked == true ? 3
                : NavHistory.IsChecked == true ? 4
                : NavTrackingPlaylist.IsChecked == true ? 5
                : NavThumbnailEmbedder.IsChecked == true ? 6
                : NavErrors.IsChecked == true ? 7 : NavSettings.IsChecked == true ? 8 : NavShortcuts.IsChecked == true ? 9 : 10;
            int next = (current + (reverse ? pages.Length - 1 : 1)) % pages.Length;
            pages[next]();
            return;
        }

        if (CloseConfirmOverlay.Visibility == Visibility.Visible)
        {
            if (e.Key == Key.Escape) { CloseConfirmCancel_Click(this, new RoutedEventArgs()); e.Handled = true; }
            return;
        }

        bool control = modifiers.HasFlag(ModifierKeys.Control);
        bool shift = modifiers.HasFlag(ModifierKeys.Shift);
        bool typing = Keyboard.FocusedElement is System.Windows.Controls.Primitives.TextBoxBase
            || Keyboard.FocusedElement is System.Windows.Controls.PasswordBox;

        if (modifiers == ModifierKeys.Alt && !typing)
        {
            switch (pressedKey)
            {
                case Key.Y: ShowYouTube(); break;
                case Key.M: ShowMediaPlayer(); break;
                case Key.D: ShowAdd(); break;
                case Key.N: ShowDownloads(); break;
                case Key.H: ShowHistory(); break;
                case Key.T: ShowTrackingPlaylist(); break;
                case Key.E: ShowErrors(); break;
                case Key.S: ShowSettings(); break;
                case Key.K: ShowShortcuts(); break;
                default: return;
            }
            e.Handled = true;
            return;
        }

        if (e.Key == Key.F1 && modifiers == ModifierKeys.None)
        {
            ShowShortcuts();
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Escape && modifiers == ModifierKeys.None)
        {
            if (SearchInput.IsKeyboardFocusWithin) { SearchInput.Clear(); Keyboard.ClearFocus(); e.Handled = true; }
            else if (_addView.IsKeyboardFocusWithin) { _add.CancelCommand.Execute(null); e.Handled = true; }
            return;
        }

        if (e.Key == Key.F5 && modifiers == ModifierKeys.None)
        {
            if (NavDownloads.IsChecked == true) ShowDownloads();
            else if (NavHistory.IsChecked == true) ShowHistory();
            else if (NavTrackingPlaylist.IsChecked == true) _tracking.CheckSelectedCommand.Execute(null);
            else if (NavErrors.IsChecked == true) _errorLogView.Refresh();
            e.Handled = true;
            return;
        }

        if (control && e.Key == Key.L)
        {
            if (NavYouTube.IsChecked == true)
            {
                if (_youtubeView.FindName("AddressBox") is System.Windows.Controls.TextBox addressBox)
                { addressBox.Focus(); addressBox.SelectAll(); }
            }
            else
            {
                ShowAdd();
                if (_addView.FindName("UrlBox") is System.Windows.Controls.TextBox urlBox) { urlBox.Focus(); urlBox.SelectAll(); }
            }
            e.Handled = true; return;
        }
        if (control && e.Key == Key.O && !typing) { _downloads.OpenSelectedFolder(); e.Handled = true; return; }
        if (control && e.Key == Key.C && !typing) { _downloads.CopySelectedUrl(); e.Handled = true; return; }
        if (control && e.Key == Key.S) { SettingsStore.Save(); e.Handled = true; return; }
        if (control && e.Key == Key.Up) { _add.ChangeSelectedQuality(-1); e.Handled = true; return; }
        if (control && e.Key == Key.Down) { _add.ChangeSelectedQuality(1); e.Handled = true; return; }

        if (control && e.Key == Key.A && !typing)
        {
            if (NavAdd.IsChecked == true && _add.IsPlaylistMode) _add.AllSelected = !shift;
            else if (NavDownloads.IsChecked == true) _downloads.AllSelected = !shift;
            else if (NavTrackingPlaylist.IsChecked == true) _tracking.AllVideosSelected = !shift;
            e.Handled = true; return;
        }
        if (e.Key == Key.Delete && !typing && modifiers == ModifierKeys.Control)
        { _downloads.DeleteSelectedCommand.Execute(null); e.Handled = true; return; }
        if (e.Key == Key.Delete && !typing && modifiers == ModifierKeys.None)
        { _downloads.RemoveSelectedCommand.Execute(null); e.Handled = true; return; }

        if (control && e.Key == Key.Enter && NavAdd.IsChecked == true)
        { _add.DownloadNowCommand.Execute(null); e.Handled = true; return; }
        if (e.Key == Key.Enter && modifiers == ModifierKeys.None && NavAdd.IsChecked == true && !typing)
        {
            if (_add.HasContent) _add.DownloadNowCommand.Execute(null);
            else _add.GetVideoCommand.Execute(null);
            e.Handled = true; return;
        }
        if (e.Key == Key.Enter && modifiers == ModifierKeys.None && !typing && NavDownloads.IsChecked == true)
        { _downloads.OpenSelectedFile(); e.Handled = true; return; }

        if (!control) return;
        switch (e.Key)
        {
            case Key.D1: case Key.NumPad1: ShowYouTube(); e.Handled = true; break;
            case Key.D2: case Key.NumPad2: ShowMediaPlayer(); e.Handled = true; break;
            case Key.D3: case Key.NumPad3: ShowAdd(); e.Handled = true; break;
            case Key.D4: case Key.NumPad4: ShowDownloads(); e.Handled = true; break;
            case Key.D5: case Key.NumPad5: ShowHistory(); e.Handled = true; break;
            case Key.D6: case Key.NumPad6: ShowTrackingPlaylist(); e.Handled = true; break;
            case Key.D7: case Key.NumPad7: ShowErrors(); e.Handled = true; break;
            case Key.D8: case Key.NumPad8: ShowSettings(); e.Handled = true; break;
            case Key.D9: case Key.NumPad9: ShowShortcuts(); e.Handled = true; break;
            case Key.M: ShowThumbnailEmbedder(); e.Handled = true; break;
            case Key.P: _downloads.PauseAllCommand.Execute(null); e.Handled = true; break;
            case Key.R: _downloads.ResumeAllCommand.Execute(null); e.Handled = true; break;
            case Key.F when shift && NavTrackingPlaylist.IsChecked == true:
                _tracking.CheckAllCommand.Execute(null); e.Handled = true; break;
            case Key.F:
                if (NavDownloads.IsChecked != true && NavTrackingPlaylist.IsChecked != true) ShowDownloads();
                SearchInput.Focus(); SearchInput.SelectAll(); e.Handled = true; break;
            case Key.OemComma: ShowSettings(); e.Handled = true; break;
        }
    }

    void TitleBar_MouseDown(object s, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left) return;
        if (e.ClickCount == 2) Max_Click(s, e);
        else DragMove();
    }
    void Min_Click(object s, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    void Max_Click(object s, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    void Close_Click(object s, RoutedEventArgs e) => Close();

    // ---- keep the maximized window inside the work area (so the taskbar stays visible) ----
    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        ((HwndSource)PresentationSource.FromVisual(this)).AddHook(WndProc);
    }

    IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == 0x0024) { AdjustMaxSize(hwnd, lParam); handled = true; }   // WM_GETMINMAXINFO
        return IntPtr.Zero;
    }

    static void AdjustMaxSize(IntPtr hwnd, IntPtr lParam)
    {
        var mmi = Marshal.PtrToStructure<MINMAXINFO>(lParam);
        IntPtr monitor = MonitorFromWindow(hwnd, 2 /*MONITOR_DEFAULTTONEAREST*/);
        if (monitor != IntPtr.Zero)
        {
            var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
            GetMonitorInfo(monitor, ref info);
            mmi.ptMaxPosition.x = Math.Abs(info.rcWork.left - info.rcMonitor.left);
            mmi.ptMaxPosition.y = Math.Abs(info.rcWork.top - info.rcMonitor.top);
            mmi.ptMaxSize.x = Math.Abs(info.rcWork.right - info.rcWork.left);
            mmi.ptMaxSize.y = Math.Abs(info.rcWork.bottom - info.rcWork.top);
        }
        Marshal.StructureToPtr(mmi, lParam, true);
    }

    [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr hwnd, int flags);
    [DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

    [StructLayout(LayoutKind.Sequential)] struct POINT { public int x, y; }
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int left, top, right, bottom; }
    [StructLayout(LayoutKind.Sequential)]
    struct MINMAXINFO { public POINT ptReserved, ptMaxSize, ptMaxPosition, ptMinTrackSize, ptMaxTrackSize; }
    [StructLayout(LayoutKind.Sequential)]
    struct MONITORINFO { public int cbSize; public RECT rcMonitor, rcWork; public int dwFlags; }
}
