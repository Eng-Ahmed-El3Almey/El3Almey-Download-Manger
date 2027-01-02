using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using El3Almey.Services;

namespace El3Almey.ViewModels;

public enum DownloadStatus { Downloading, Paused, Completed, Failed, Queued }

public partial class DownloadItem : ObservableObject
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Url { get; set; } = "";
    public string VideoId { get; set; } = "";
    public bool IsAudio { get; set; }
    public bool IsSubtitleOnly { get; set; }
    public string SubtitleFormats { get; set; } = "VTT";
    public int Height { get; set; } = 1080;
    public int Kbps { get; set; } = 192;
    public string Format { get; set; } = "MP4";
    public TimeSpan? Duration { get; set; }
    public string AudioTrackLanguage { get; set; } = "default";
    public string SubtitleTrackLanguage { get; set; } = "none";
    [ObservableProperty] private string _downloadedSubtitleLanguages = "";
    public bool AddThumbnail { get; set; }
    public bool IncludeChapters { get; set; }
    public string OutputFolder { get; set; } = "";
    public string FileBaseName { get; set; } = "";
    public string PlaylistGroupId { get; set; } = "";
    public string PlaylistUrl { get; set; } = "";
    public string PlaylistTitle { get; set; } = "";
    public int PlaylistIndex { get; set; }
    public int PlaylistCount { get; set; }
    // PlaylistIndex is the original YouTube position. The first item in a resumed
    // batch may therefore be 56, so representative identity must be stored separately.
    public bool IsPlaylistGroupRepresentative { get; set; }
    public bool IsPlaylist => !string.IsNullOrWhiteSpace(PlaylistGroupId);
    public bool IsPlaylistRepresentative => IsPlaylist && (IsPlaylistGroupRepresentative || PlaylistIndex == 1);
    public bool CanOpenPlaylist => IsPlaylistRepresentative;
    public bool CanTrackPlaylist => IsPlaylistRepresentative;
    public bool CanShowPrimaryAction => IsPlaylistRepresentative
        ? PlaylistUnfinishedCount > 0 || PlaylistFileCount < Math.Max(0, PlaylistCount)
        : Status != DownloadStatus.Failed;
    public bool CanOpenFolder => Status != DownloadStatus.Failed && (!string.IsNullOrWhiteSpace(OutputFolder) || !string.IsNullOrWhiteSpace(FilePath));
    public string PlaylistTotalSizeText => IsPlaylistRepresentative && PlaylistTotalBytes > 0 ? $"Total {Fmt.Bytes(PlaylistTotalBytes)}" : "";
    public long PlaylistTotalBytes { get; private set; }
    public TimeSpan? PlaylistTotalDuration { get; private set; }
    public int PlaylistFileCount { get; private set; }
    public string HoverInfo
    {
        get
        {
            string title = DisplayTitle;
            long bytes = IsPlaylistRepresentative ? PlaylistTotalBytes : TotalBytes;
            TimeSpan? duration = IsPlaylistRepresentative ? PlaylistTotalDuration : Duration;
            string quality = IsSubtitleOnly ? $"Subtitles only • {SubtitleFormats}" : IsAudio ? $"{Format} • {Kbps} kbps" : $"{Format} • {Height}p";
            string path = IsPlaylistRepresentative ? OutputFolder : GetDisplayPath();
            var lines = new List<string> { $"Title: {title}", $"Size: {(bytes > 0 ? Fmt.Bytes(bytes) : "—")}",
                $"Duration: {(duration.HasValue ? Fmt.Duration(duration) : "—")}", $"Quality: {quality}", $"Path: {path}" };
            if (IsPlaylistRepresentative) lines.Add($"File Count: {PlaylistFileCount}");
            return string.Join(Environment.NewLine, lines);
        }
    }

    string GetDisplayPath()
    {
        if (!string.IsNullOrWhiteSpace(FilePath)) return FilePath;
        string extension = (Format ?? "").Trim().TrimStart('.').ToLowerInvariant();
        string name = string.IsNullOrWhiteSpace(FileBaseName) ? Title : FileBaseName;
        return string.IsNullOrWhiteSpace(OutputFolder) ? name : Path.Combine(OutputFolder, name + (extension.Length > 0 ? "." + extension : ""));
    }
    public string DisplayTitle => IsPlaylistRepresentative ? PlaylistTitle : (IsPlaylist && PlaylistIndex > 0 && !string.IsNullOrWhiteSpace(FileBaseName) ? FileBaseName : Title);
    // A playlist representative must display the playlist title; only child rows
    // displayed inside the playlist detail panel should use the individual video title.
    public string HistoryDisplayTitle => IsPlaylistRepresentative ? PlaylistTitle : (IsPlaylist ? PlaylistVideoDisplayTitle : DisplayTitle);
    public string HistoryDisplayDetails => IsPlaylistRepresentative
        ? $"Playlist • {PlaylistCount} videos • {Details}"
        : IsPlaylist
            ? (!string.Equals(FileBaseName, Title, StringComparison.Ordinal) ? $"{Details} • {FileBaseName}" : Details)
            : DisplayDetails;
    public string PlaylistVideoDisplayTitle => IsPlaylist && PlaylistIndex > 0 && !string.IsNullOrWhiteSpace(FileBaseName) ? FileBaseName : Title;
    public string SubtitleLanguagesText => string.IsNullOrWhiteSpace(DownloadedSubtitleLanguages)
        ? ""
        : "Subtitles: " + string.Join(", ", DownloadedSubtitleLanguages.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct(StringComparer.OrdinalIgnoreCase));
    public string DisplayDetails
    {
        get
        {
            string details = IsPlaylistRepresentative ? $"Playlist • {PlaylistCount} videos • {Details}"
                : (IsPlaylist && !string.Equals(FileBaseName, Title, StringComparison.Ordinal) ? $"{Details} • {FileBaseName}" : Details);
            if (!string.IsNullOrWhiteSpace(SubtitleLanguagesText))
                details = string.IsNullOrWhiteSpace(details) ? SubtitleLanguagesText : $"{details} • {SubtitleLanguagesText}";
            return details;
        }
    }
    double _displayProgress;
    string _displayStatusText = "";
    bool _playlistHasActiveDownloads;
    Brush _displayStatusFg = B("#4A9BFF");
    Brush _displayStatusBg = B("#14325F");
    public double DisplayProgress => IsPlaylistRepresentative ? _displayProgress : Progress;
    public string DisplayProgressText => IsPlaylistRepresentative ? $"{DisplayProgress:0}% • {PlaylistCompletedCount}/{PlaylistCount}" : ProgressText;
    public int PlaylistCompletedCount { get; private set; }
    public int PlaylistFailedCount { get; private set; }
    public int PlaylistUnfinishedCount { get; private set; }
    public string DisplayStatusText => IsPlaylistRepresentative ? _displayStatusText : StatusText;
    public Brush DisplayStatusFg => IsPlaylistRepresentative ? _displayStatusFg : StatusFg;
    public Brush DisplayStatusBg => IsPlaylistRepresentative ? _displayStatusBg : StatusBg;
    public bool CanRetryAction => CanRetry || CanRetryPlaylist;

    public void UpdatePlaylistSummary(IReadOnlyCollection<DownloadItem> children)
    {
        if (!IsPlaylistRepresentative || children.Count == 0) return;
        _displayProgress = children.Average(x => x.Progress);
        _playlistHasActiveDownloads = children.Any(x => x.Status == DownloadStatus.Downloading);
        PlaylistCompletedCount = children.Count(x => x.Status == DownloadStatus.Completed);
        PlaylistFailedCount = children.Count(x => x.Status == DownloadStatus.Failed);
        PlaylistUnfinishedCount = children.Count(x => x.Status != DownloadStatus.Completed);
        PlaylistTotalBytes = children.Sum(x => Math.Max(0, x.TotalBytes));
        PlaylistTotalDuration = children.Any(x => x.Duration.HasValue) ? TimeSpan.FromSeconds(children.Sum(x => x.Duration?.TotalSeconds ?? 0)) : null;
        PlaylistFileCount = children.Count;
        _displayStatusText = children.All(x => x.Status == DownloadStatus.Completed) ? Loc.T("S.St.Completed")
            : children.Any(x => x.Status == DownloadStatus.Downloading) ? Loc.T("S.St.Downloading")
            : children.Any(x => x.Status == DownloadStatus.Failed) ? Loc.T("S.St.Failed")
            : children.Any(x => x.Status == DownloadStatus.Queued) ? Loc.T("S.St.Queued")
            : Loc.T("S.St.Paused");
        _displayStatusFg = children.All(x => x.Status == DownloadStatus.Completed) ? B("#2FD27A")
            : children.Any(x => x.Status == DownloadStatus.Downloading) ? B("#4A9BFF")
            : children.Any(x => x.Status == DownloadStatus.Failed) ? B("#FF5468")
            : children.Any(x => x.Status == DownloadStatus.Queued) ? B("#A78BFA") : B("#F5A524");
        _displayStatusBg = children.All(x => x.Status == DownloadStatus.Completed) ? B("#0F3A2A")
            : children.Any(x => x.Status == DownloadStatus.Downloading) ? B("#14325F")
            : children.Any(x => x.Status == DownloadStatus.Failed) ? B("#431A25")
            : children.Any(x => x.Status == DownloadStatus.Queued) ? B("#2A1F57") : B("#3D2A10");
        OnPropertyChanged(nameof(DisplayProgress)); OnPropertyChanged(nameof(DisplayProgressText));
        OnPropertyChanged(nameof(DisplayStatusText)); OnPropertyChanged(nameof(DisplayStatusFg));
        OnPropertyChanged(nameof(PlaylistTotalSizeText)); OnPropertyChanged(nameof(HistorySizeText)); OnPropertyChanged(nameof(CanOpenPlaylist)); OnPropertyChanged(nameof(HoverInfo));
        OnPropertyChanged(nameof(IsCompleted)); OnPropertyChanged(nameof(PlaylistUnfinishedCount)); OnPropertyChanged(nameof(CanRetry)); OnPropertyChanged(nameof(CanRetryPlaylist)); OnPropertyChanged(nameof(CanRetryAction)); OnPropertyChanged(nameof(CanShowPrimaryAction)); OnPropertyChanged(nameof(PrimaryIcon)); OnPropertyChanged(nameof(PrimaryActionTooltip)); OnPropertyChanged(nameof(PrimaryActionLabel));
    }
    public bool WantsStart { get; set; }
    public DateTime AddedAt { get; set; } = DateTime.Now;

    [ObservableProperty] private string _title = "";
    [ObservableProperty] private string? _thumbnail;
    [ObservableProperty] private string _details = "";
    [ObservableProperty] private string _filePath = "";
    [ObservableProperty] private string _error = "";
    [ObservableProperty] private double _progress;
    [ObservableProperty] private long _totalBytes;
    [ObservableProperty] private DownloadStatus _status;
    [ObservableProperty] private DateTime? _finishedAt;
    [ObservableProperty] private bool _isSelected;
    [ObservableProperty] private bool _isMenuOpen;

    public string StatusText => Loc.T("S.St." + Status);
    public string ProgressText => $"{Progress:0}%";
    public string SizeText => TotalBytes <= 0 ? "—"
        : $"{Fmt.Bytes((long)(TotalBytes * Progress / 100.0))} / {Fmt.Bytes(TotalBytes)}";
    public string TotalSizeText => TotalBytes <= 0 ? "—" : Fmt.Bytes(TotalBytes);
    public string DurationText => Duration.HasValue ? Fmt.Duration(Duration.Value) : "Duration unavailable";
    public string HistorySizeText => IsPlaylistRepresentative && PlaylistTotalBytes > 0 ? Fmt.Bytes(PlaylistTotalBytes) : TotalSizeText;
    public string DateText => (FinishedAt ?? AddedAt).ToString("g");
    public bool IsCompleted => IsPlaylistRepresentative
        ? PlaylistFileCount > 0 && PlaylistCompletedCount == PlaylistFileCount
        : Status == DownloadStatus.Completed;
    // Per-video Retry appears only on the exact failed video. The representative row gets
    // a separate playlist-level action when any child has failed.
    public bool CanRetry => Status == DownloadStatus.Failed;
    public bool CanShowPlaylistItemPrimaryAction => Status != DownloadStatus.Failed;
    public bool CanRetryPlaylist => IsPlaylistRepresentative && PlaylistFailedCount > 0;
    public string PrimaryActionLabel => IsPlaylistRepresentative
        ? (_playlistHasActiveDownloads ? "Pause" : "Resume")
        : Status switch
        {
            DownloadStatus.Downloading => "Pause",
            DownloadStatus.Completed => "Open",
            DownloadStatus.Paused => "Resume",
            _ => "Start"
        };

    public string PrimaryActionTooltip => IsPlaylistRepresentative
        ? (_playlistHasActiveDownloads ? "Pause playlist" : "Start / resume playlist")
        : Status switch
        {
            DownloadStatus.Downloading => "Pause download",
            DownloadStatus.Completed => "Play file",
            DownloadStatus.Failed => "Retry download",
            DownloadStatus.Paused => "Resume download",
            _ => "Start download"
        };

    public string PrimaryIcon => IsPlaylistRepresentative
        ? (_playlistHasActiveDownloads ? "\uE769" : "\uE768")
        : Status switch
        {
            DownloadStatus.Downloading => "\uE769",   // pause
            DownloadStatus.Failed => "\uE72C",        // retry
            _ => "\uE768"                             // play
        };

    static Brush B(string hex)
    {
        var brush = (Brush)new BrushConverter().ConvertFromString(hex)!;
        // WPF Freezables created/queried by background download callbacks must be frozen
        // before they can safely cross dispatcher/thread boundaries.
        if (brush.CanFreeze && !brush.IsFrozen) brush.Freeze();
        return brush;
    }
    public Brush StatusFg => Status switch
    {
        DownloadStatus.Downloading => B("#4A9BFF"),
        DownloadStatus.Completed => B("#2FD27A"),
        DownloadStatus.Paused => B("#F5A524"),
        DownloadStatus.Failed => B("#FF5468"),
        _ => B("#A78BFA")
    };
    public Brush StatusBg => Status switch
    {
        DownloadStatus.Downloading => B("#14325F"),
        DownloadStatus.Completed => B("#0F3A2A"),
        DownloadStatus.Paused => B("#3D2A10"),
        DownloadStatus.Failed => B("#431A25"),
        _ => B("#2A1F57")
    };

    public void RefreshLanguage() => OnPropertyChanged(nameof(StatusText));

    partial void OnTitleChanged(string value) { OnPropertyChanged(nameof(DisplayTitle)); OnPropertyChanged(nameof(PlaylistVideoDisplayTitle)); OnPropertyChanged(nameof(HistoryDisplayTitle)); OnPropertyChanged(nameof(HoverInfo)); }
    partial void OnDetailsChanged(string value) { OnPropertyChanged(nameof(DisplayDetails)); OnPropertyChanged(nameof(HistoryDisplayDetails)); }
    partial void OnDownloadedSubtitleLanguagesChanged(string value)
    {
        OnPropertyChanged(nameof(SubtitleLanguagesText));
        OnPropertyChanged(nameof(DisplayDetails));
        OnPropertyChanged(nameof(HoverInfo));
    }
    partial void OnFilePathChanged(string value) => OnPropertyChanged(nameof(HoverInfo));
    partial void OnStatusChanged(DownloadStatus value)
    {
        foreach (var n in new[] { nameof(StatusText), nameof(StatusFg), nameof(StatusBg), nameof(PrimaryIcon), nameof(PrimaryActionLabel),
                                  nameof(CanOpenFolder), nameof(IsCompleted), nameof(CanRetry), nameof(CanRetryPlaylist), nameof(CanRetryAction), nameof(CanShowPrimaryAction), nameof(CanShowPlaylistItemPrimaryAction), nameof(DisplayStatusText), nameof(DisplayStatusFg), nameof(DisplayStatusBg), nameof(PrimaryActionTooltip), nameof(PrimaryActionLabel) })
            OnPropertyChanged(n);
    }
    partial void OnProgressChanged(double value) { OnPropertyChanged(nameof(ProgressText)); OnPropertyChanged(nameof(SizeText)); OnPropertyChanged(nameof(DisplayProgress)); OnPropertyChanged(nameof(DisplayProgressText)); }
    partial void OnTotalBytesChanged(long value) { OnPropertyChanged(nameof(SizeText)); OnPropertyChanged(nameof(TotalSizeText)); OnPropertyChanged(nameof(HoverInfo)); }
    partial void OnFinishedAtChanged(DateTime? value) => OnPropertyChanged(nameof(DateText));
}
