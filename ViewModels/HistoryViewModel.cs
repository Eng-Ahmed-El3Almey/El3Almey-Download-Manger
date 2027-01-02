using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using El3Almey.Services;

namespace El3Almey.ViewModels;

public partial class HistoryViewModel : ObservableObject
{
    readonly DownloadManager _mgr;
    public ObservableCollection<DownloadItem> Items { get; } = new();
    public ObservableCollection<DownloadItem> PlaylistItems { get; } = new();
    [ObservableProperty] private bool _isPlaylistDetailOpen;
    [ObservableProperty] private string _playlistDetailTitle = "";
    [ObservableProperty] private string _playlistDetailSummary = "";
    [ObservableProperty] private string _searchText = "";
    public IReadOnlyList<string> FilterOptions { get; } = new[] { "All", "Video", "Audio", "Playlist", "Channel" };
    [ObservableProperty] private string _selectedFilter = "All";

    public Func<string, bool>? Confirm { get; set; }
    public Action<TrackedPlaylist>? TrackPlaylistRequested { get; set; }
    public bool IsEmpty => Items.Count == 0;
    public string CountText => $"{Items.Count} {Loc.T("S.Items")}";

    public HistoryViewModel(DownloadManager mgr)
    {
        _mgr = mgr;
        _mgr.Changed += Refresh;
        Loc.Changed += () => { foreach (var i in _mgr.Items) i.RefreshLanguage(); OnPropertyChanged(nameof(CountText)); };
        Refresh();
    }

    partial void OnSearchTextChanged(string value) => Refresh();
    partial void OnSelectedFilterChanged(string value) => Refresh();

    public void Refresh()
    {
        var allItems = _mgr.Items.ToList();
        var history = allItems.Where(i => !i.IsPlaylist
            && i.Status is DownloadStatus.Completed or DownloadStatus.Failed).ToList();
        var regular = history;
        var playlistGroups = allItems.Where(i => i.IsPlaylist)
            .GroupBy(i => NormalizePlaylistUrl(i.PlaylistUrl), StringComparer.OrdinalIgnoreCase)
            .Where(g => !string.IsNullOrWhiteSpace(g.Key));

        IEnumerable<DownloadItem> query = SelectedFilter switch
        {
            "Video" => regular.Where(i => !i.IsAudio && !IsChannelUrl(i.Url)),
            "Audio" => regular.Where(i => i.IsAudio),
            "Playlist" => Array.Empty<DownloadItem>(),
            "Channel" => regular.Where(i => IsChannelUrl(i.Url)),
            _ => regular
        };

        var rows = query.ToList();

        // Keep each playlist as one History row in both All and Playlist filters.
        // The playlist becomes visible only when every child has reached a terminal state.
        if (SelectedFilter is "All" or "Playlist")
        {
            foreach (var group in playlistGroups)
            {
                var allChildren = group.ToList();
                // A playlist can be downloaded in multiple batches. Keep one visible
                // record per YouTube video ID, preferring a completed record with a
                // real file over stale paused/queued records from an earlier attempt.
                var children = GetBestPlaylistRecords(allChildren);
                // Show one grouped playlist row as soon as at least one child
                // reaches History. Active/queued children stay inside the playlist
                // details and are not exposed as separate History rows.
                if (children.Count == 0 || !children.Any(i =>
                    i.Status is DownloadStatus.Completed or DownloadStatus.Failed))
                    continue;

                var representative = allChildren
                    .Where(i => i.IsPlaylistRepresentative)
                    .OrderByDescending(i => i.FinishedAt ?? i.AddedAt)
                    .FirstOrDefault()
                    ?? children.OrderByDescending(i => i.FinishedAt ?? i.AddedAt).First();

                representative.UpdatePlaylistSummary(children);
                representative.PlaylistCount = children.Count;
                rows.Add(representative);
            }
        }

        if (!string.IsNullOrWhiteSpace(SearchText))
            rows = rows.Where(i => (i.IsPlaylist ? i.PlaylistTitle : i.Title)
                .Contains(SearchText, StringComparison.OrdinalIgnoreCase)).ToList();

        var list = rows.OrderByDescending(i => i.FinishedAt ?? i.AddedAt).ToList();
        Items.Clear();
        foreach (var i in list) Items.Add(i);
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(CountText));
    }

    static List<DownloadItem> GetBestPlaylistRecords(IEnumerable<DownloadItem> records)
    {
        return records
            .GroupBy(item => !string.IsNullOrWhiteSpace(item.VideoId)
                ? item.VideoId.Trim()
                : item.Id.ToString("N"), StringComparer.OrdinalIgnoreCase)
            .Select(group => group
                .OrderByDescending(item => item.Status == DownloadStatus.Completed
                    && !string.IsNullOrWhiteSpace(item.FilePath)
                    && File.Exists(item.FilePath))
                .ThenByDescending(item => item.Status == DownloadStatus.Completed)
                .ThenByDescending(item => item.Status == DownloadStatus.Downloading)
                .ThenByDescending(item => item.Status == DownloadStatus.Queued)
                .ThenByDescending(item => item.FinishedAt ?? item.AddedAt)
                .First())
            .ToList();
    }

    static string NormalizePlaylistUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return "";
        if (Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri))
        {
            var listId = System.Web.HttpUtility.ParseQueryString(uri.Query)["list"];
            if (!string.IsNullOrWhiteSpace(listId))
                return "youtube-playlist:" + listId.Trim();
            return uri.GetLeftPart(UriPartial.Path).TrimEnd('/');
        }
        return url.Trim().TrimEnd('/');
    }

    static bool IsChannelUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return false;
        return url.Contains("youtube.com/@", StringComparison.OrdinalIgnoreCase)
            || url.Contains("youtube.com/channel/", StringComparison.OrdinalIgnoreCase)
            || url.Contains("youtube.com/c/", StringComparison.OrdinalIgnoreCase)
            || url.Contains("youtube.com/user/", StringComparison.OrdinalIgnoreCase);
    }

    [RelayCommand] void Open(DownloadItem i) => FileActions.OpenFile(i.FilePath);

    [RelayCommand]
    void OpenPlaylistDetails(DownloadItem item)
    {
        if (!item.IsPlaylistRepresentative) return;
        var playlistKey = NormalizePlaylistUrl(item.PlaylistUrl);
        var allChildren = _mgr.Items.Where(i => i.IsPlaylist
                && NormalizePlaylistUrl(i.PlaylistUrl).Equals(playlistKey, StringComparison.OrdinalIgnoreCase))
            .ToList();
        var children = GetBestPlaylistRecords(allChildren)
            .OrderBy(i => i.PlaylistIndex).ThenBy(i => i.AddedAt).ToList();
        PlaylistItems.Clear();
        foreach (var child in children) PlaylistItems.Add(child);
        PlaylistDetailTitle = item.PlaylistTitle;
        long total = children.Sum(i => Math.Max(0, i.TotalBytes));
        PlaylistDetailSummary = $"{children.Count} videos • {children.Count(i => i.Status == DownloadStatus.Completed)} completed • {children.Count(i => i.Status == DownloadStatus.Failed)} failed" +
            (total > 0 ? $" • Total size: {Fmt.Bytes(total)}" : " • Total size unavailable");
        IsPlaylistDetailOpen = true;
    }

    [RelayCommand] void BackFromPlaylist() => IsPlaylistDetailOpen = false;

    [RelayCommand]
    void PlaylistItemAction(DownloadItem item)
    {
        if (item.Status == DownloadStatus.Completed) FileActions.OpenFile(item.FilePath);
        else _mgr.Retry(item);
    }

    [RelayCommand] void RetryVideo(DownloadItem item) { if (item.Status != DownloadStatus.Completed) _mgr.Retry(item); }
    [RelayCommand] void OpenFolder(DownloadItem i) => FileActions.ShowInFolder(i.FilePath, i.OutputFolder);
    [RelayCommand]
    void TrackPlaylist(DownloadItem item)
    {
        if (!item.CanTrackPlaylist) return;
        var playlistKey = NormalizePlaylistUrl(item.PlaylistUrl);
        var children = _mgr.Items.Where(x => x.IsPlaylist
                && NormalizePlaylistUrl(x.PlaylistUrl).Equals(playlistKey, StringComparison.OrdinalIgnoreCase))
            .OrderBy(x => x.PlaylistIndex).ThenBy(x => x.AddedAt).ToList();
        if (children.Count == 0) return;
        var first = children[0];
        var record = new TrackedPlaylist
        {
            Url = item.PlaylistUrl,
            Title = item.PlaylistTitle,
            Channel = "",
            Thumbnail = item.Thumbnail ?? "",
            KnownVideoIds = children.Select(x => x.VideoId).Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
            IsAudio = first.IsAudio,
            Height = first.Height,
            Kbps = first.Kbps,
            Format = first.Format,
            AudioTrackLanguage = first.AudioTrackLanguage,
            SubtitleTrackLanguage = first.SubtitleTrackLanguage,
            IncludeChapters = first.IncludeChapters,
            OutputFolder = first.OutputFolder,
            CreateSubfolder = false,
            NumberItems = children.Any(x => { var separator = x.FileBaseName.IndexOf(" - ", StringComparison.Ordinal); return separator > 0 && int.TryParse(x.FileBaseName[..separator], out _); }),
            NumberWidth = Math.Max(2, children.Select(x => { var separator = x.FileBaseName.IndexOf(" - ", StringComparison.Ordinal); return separator > 0 && int.TryParse(x.FileBaseName[..separator], out _) ? separator : 0; }).DefaultIfEmpty(2).Max()),
            LastPlaylistIndex = children.Max(x => x.PlaylistIndex)
        };
        TrackPlaylistRequested?.Invoke(record);
    }


    [RelayCommand]
    void Remove(DownloadItem item)
    {
        if (item.IsPlaylist)
        {
            var key = NormalizePlaylistUrl(item.PlaylistUrl);
            var records = _mgr.Items.Where(x => x.IsPlaylist
                    && NormalizePlaylistUrl(x.PlaylistUrl).Equals(key, StringComparison.OrdinalIgnoreCase))
                .ToList();
            if (records.Count == 0 || records.Any(x =>
                x.Status is not (DownloadStatus.Completed or DownloadStatus.Failed)))
                return;
            // Remove the playlist's History records as a group; keep downloaded files.
            _mgr.Remove(records, false);
            return;
        }
        if (item.Status is DownloadStatus.Completed or DownloadStatus.Failed)
            _mgr.Remove(new[] { item }, false);
    }

    [RelayCommand]
    void ClearAll()
    {
        var regularHistory = _mgr.Items.Where(i => !i.IsPlaylist
            && i.Status is DownloadStatus.Completed or DownloadStatus.Failed).ToList();
        var completedPlaylistVideos = _mgr.Items.Where(i => i.IsPlaylist
            && i.Status is DownloadStatus.Completed or DownloadStatus.Failed).ToList();
        var allHistory = regularHistory.Concat(completedPlaylistVideos).Distinct().ToList();
        if (allHistory.Count == 0) return;
        if (Confirm != null && !Confirm(Loc.T("S.ClearConfirm"))) return;
        _mgr.Remove(allHistory, false);
    }
}
