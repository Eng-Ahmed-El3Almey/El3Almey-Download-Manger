using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using El3Almey.Services;

namespace El3Almey.ViewModels;

public partial class TrackedPlaylistViewModel : ObservableObject
{
    readonly DownloadManager _manager;
    readonly ObservableCollection<TrackedPlaylist> _records = new();
    [ObservableProperty] private TrackedPlaylist? _selectedPlaylist;
    [ObservableProperty] private bool _isChecking;
    [ObservableProperty] private string _statusMessage = "";
    [ObservableProperty] private int _newVideoCount;
    [ObservableProperty] private string _searchText = "";
    [ObservableProperty] private bool _allVideosSelected;

    public ObservableCollection<TrackedPlaylist> Playlists { get; } = new();
    public ObservableCollection<TrackedPlaylist> VisiblePlaylists { get; } = new();
    public ObservableCollection<EntryInfo> NewVideos { get; } = new();
    public ObservableCollection<EntryInfo> VisibleNewVideos { get; } = new();
    public bool HasNewVideos => NewVideos.Count > 0;
    public string PlaylistCountText => Playlists.Count.ToString();
    public int SelectedVideoCount => NewVideos.Count(x => x.IsSelected);
    public bool HasSelectedVideos => SelectedVideoCount > 0;
    public bool HasSelectedPlaylist => SelectedPlaylist != null;
    public bool CanCheck => HasSelectedPlaylist && !IsChecking;
    public bool CanCheckAll => Playlists.Count > 0 && !IsChecking;
    public bool CanDownloadAll => Playlists.Count > 1 && !IsChecking;

    partial void OnSelectedPlaylistChanged(TrackedPlaylist? value)
    {
        OnPropertyChanged(nameof(HasSelectedPlaylist));
        OnPropertyChanged(nameof(CanCheck));
        NewVideos.Clear();
        NewVideoCount = value?.NewVideoCount ?? 0;
        OnPropertyChanged(nameof(HasNewVideos));
        OnPropertyChanged(nameof(LastCheckedText));
        RestorePendingRows(value);
    }
    partial void OnSearchTextChanged(string value)
    {
        RefreshVisiblePlaylists();
        RefreshVisibleVideos();
    }
    void RefreshVisiblePlaylists()
    {
        VisiblePlaylists.Clear();
        IEnumerable<TrackedPlaylist> query = Playlists;
        if (!string.IsNullOrWhiteSpace(SearchText))
            query = query.Where(x => x.Title.Contains(SearchText, StringComparison.OrdinalIgnoreCase)
                || x.Channel.Contains(SearchText, StringComparison.OrdinalIgnoreCase));
        foreach (var playlist in query) VisiblePlaylists.Add(playlist);
        if (SelectedPlaylist != null && !VisiblePlaylists.Contains(SelectedPlaylist))
            VisiblePlaylists.Insert(0, SelectedPlaylist);
    }
    partial void OnAllVideosSelectedChanged(bool value)
    {
        foreach (var video in NewVideos) video.IsSelected = value;
        RefreshVisibleVideos();
        OnPropertyChanged(nameof(SelectedVideoCount));
        OnPropertyChanged(nameof(HasSelectedVideos));
    }
    void RefreshVisibleVideos()
    {
        VisibleNewVideos.Clear();
        IEnumerable<EntryInfo> query = NewVideos;
        if (!string.IsNullOrWhiteSpace(SearchText)
            && !(SelectedPlaylist?.Title.Contains(SearchText, StringComparison.OrdinalIgnoreCase) ?? false)
            && !(SelectedPlaylist?.Channel.Contains(SearchText, StringComparison.OrdinalIgnoreCase) ?? false))
            query = query.Where(x => x.Title.Contains(SearchText, StringComparison.OrdinalIgnoreCase)
                || x.Channel.Contains(SearchText, StringComparison.OrdinalIgnoreCase));
        foreach (var video in query) VisibleNewVideos.Add(video);
        OnPropertyChanged(nameof(SelectedVideoCount));
        OnPropertyChanged(nameof(HasSelectedVideos));
    }
    partial void OnIsCheckingChanged(bool value)
    {
        OnPropertyChanged(nameof(CanCheck));
        OnPropertyChanged(nameof(CanCheckAll));
    }
    public string LastCheckedText => SelectedPlaylist?.LastCheckedAt?.ToString("g") ?? (Loc.Language == "ar" ? "لم يتم الفحص بعد" : "Never checked");

    public TrackedPlaylistViewModel(DownloadManager manager)
    {
        _manager = manager;
        _manager.ItemRemoving += RestoreRemovedPlaylistVideo;
        foreach (var item in TrackingPlaylistStore.Load()) { _records.Add(item); Playlists.Add(item); }
        RefreshVisiblePlaylists();
        if (Playlists.Count > 0) SelectedPlaylist = Playlists[0];
        Loc.Changed += RefreshLabels;
    }

    void RestoreRemovedPlaylistVideo(DownloadItem download)
    {
        if (string.IsNullOrWhiteSpace(download.VideoId)) return;

        // Older download records may have an empty PlaylistUrl. Use the saved
        // playlist title as a safe fallback when it identifies one tracked playlist.
        var matches = _records.Where(x =>
            (!string.IsNullOrWhiteSpace(download.PlaylistUrl)
                && x.Url.Equals(download.PlaylistUrl, StringComparison.OrdinalIgnoreCase))
            || (string.IsNullOrWhiteSpace(download.PlaylistUrl)
                && !string.IsNullOrWhiteSpace(download.PlaylistTitle)
                && x.Title.Equals(download.PlaylistTitle, StringComparison.OrdinalIgnoreCase)))
            .ToList();
        if (matches.Count != 1) return;
        var playlist = matches[0];

        // A removed record must no longer suppress this video in Tracking, regardless
        // of whether it came from Downloads or History. Keep it known only when another
        // download/history record for the same video still exists.
        bool alreadyTracked = _manager.Items.Any(x =>
            !ReferenceEquals(x, download)
            && x.VideoId.Equals(download.VideoId, StringComparison.OrdinalIgnoreCase));
        if (alreadyTracked) return;

        playlist.KnownVideoIds.RemoveAll(x =>
            x.Equals(download.VideoId, StringComparison.OrdinalIgnoreCase));
        if (!playlist.PendingNewVideoIds.Contains(download.VideoId, StringComparer.OrdinalIgnoreCase))
            playlist.PendingNewVideoIds.Add(download.VideoId);
        if (!playlist.RestorePendingVideoIds.Contains(download.VideoId, StringComparer.OrdinalIgnoreCase))
            playlist.RestorePendingVideoIds.Add(download.VideoId);

        if (!playlist.PendingNewVideos.Any(x => x.Id.Equals(download.VideoId, StringComparison.OrdinalIgnoreCase)))
        {
            playlist.PendingNewVideos.Add(new EntryInfo
            {
                Index = Math.Max(1, download.PlaylistIndex),
                Id = download.VideoId,
                Title = string.IsNullOrWhiteSpace(download.Title) ? "Video " + download.PlaylistIndex : download.Title,
                Channel = playlist.Channel,
                Duration = download.Duration,
                QualityText = download.IsAudio ? $"{download.Kbps} kbps" : $"{download.Height}p",
                SizeText = download.TotalBytes > 0 ? Fmt.Bytes(download.TotalBytes) : "—",
                Thumb = string.IsNullOrWhiteSpace(download.Thumbnail)
                    ? YouTubeService.Thumb(download.VideoId, "mqdefault") : download.Thumbnail
            });
        }

        playlist.PendingNewVideos = playlist.PendingNewVideos
            .OrderBy(x => x.Index).ToList();
        playlist.NewVideoCount = playlist.PendingNewVideoIds.Count;
        TrackingPlaylistStore.Save(_records);

        if (ReferenceEquals(SelectedPlaylist, playlist))
        {
            RestorePendingRows(playlist);
            StatusMessage = Loc.Language == "ar"
                ? "تمت إعادة الفيديو المحذوف إلى فيديوهات قائمة التشغيل الجديدة."
                : "The removed video was restored to the playlist's new videos.";
        }
    }

    void RefreshLabels()
    {
        OnPropertyChanged(nameof(LastCheckedText));
        OnPropertyChanged(nameof(PlaylistCountText));
    }

    public void Reload()
    {
        var selectedId = SelectedPlaylist?.Id;
        _records.Clear();
        Playlists.Clear();
        foreach (var item in TrackingPlaylistStore.Load()) { _records.Add(item); Playlists.Add(item); }
        RefreshVisiblePlaylists();
        SelectedPlaylist = Playlists.FirstOrDefault(x => x.Id == selectedId) ?? Playlists.FirstOrDefault();
        NewVideos.Clear();
        NewVideoCount = SelectedPlaylist?.NewVideoCount ?? 0;
        RestorePendingRows(SelectedPlaylist);
        OnPropertyChanged(nameof(PlaylistCountText));
        OnPropertyChanged(nameof(LastCheckedText));
        OnPropertyChanged(nameof(HasNewVideos));
        OnPropertyChanged(nameof(CanCheckAll));
        OnPropertyChanged(nameof(CanDownloadAll));
    }

    public bool Add(TrackedPlaylist item)
    {
        if (_records.Any(x => x.Url.Equals(item.Url, StringComparison.OrdinalIgnoreCase))) return false;
        item.NewVideoCount = 0;
        _records.Add(item);
        Playlists.Add(item);
        RefreshVisiblePlaylists();
        SelectedPlaylist = item;
        TrackingPlaylistStore.Save(_records);
        OnPropertyChanged(nameof(PlaylistCountText));
        OnPropertyChanged(nameof(CanCheckAll));
        OnPropertyChanged(nameof(CanDownloadAll));
        return true;
    }

    [RelayCommand]
    async Task CheckSelected()
    {
        var item = SelectedPlaylist;
        if (item == null || IsChecking) return;
        IsChecking = true;
        StatusMessage = Loc.Language == "ar" ? "جاري فحص قائمة التشغيل..." : "Checking playlist...";
        try
        {
            await CheckPlaylistAsync(item, true);
            StatusMessage = item.NewVideoCount == 0
                ? (Loc.Language == "ar" ? "القائمة محدثة. لا توجد فيديوهات جديدة." : "You're up to date. No new videos found.")
                : (Loc.Language == "ar" ? $"تم العثور على {item.NewVideoCount} فيديو جديد." : $"{item.NewVideoCount} new video(s) found.");
        }
        catch (Exception ex)
        {
            StatusMessage = (Loc.Language == "ar" ? "فشل الفحص: " : "Check failed: ") + ex.Message;
        }
        finally { IsChecking = false; }
    }

    [RelayCommand]
    async Task CheckAll()
    {
        if (IsChecking || Playlists.Count == 0) return;
        IsChecking = true;
        int succeeded = 0;
        int totalNew = 0;
        var errors = new List<string>();
        try
        {
            foreach (var item in Playlists.ToList())
            {
                StatusMessage = (Loc.Language == "ar" ? "جاري فحص: " : "Checking: ") + item.Title;
                try
                {
                    await CheckPlaylistAsync(item, ReferenceEquals(item, SelectedPlaylist));
                    succeeded++;
                    totalNew += item.NewVideoCount;
                }
                catch (Exception ex)
                {
                    errors.Add(item.Title + ": " + ex.Message);
                }
            }

            StatusMessage = errors.Count == 0
                ? (Loc.Language == "ar"
                    ? $"اكتمل فحص {succeeded} قائمة. تم العثور على {totalNew} فيديو جديد."
                    : $"Checked {succeeded} playlists. Found {totalNew} new videos.")
                : (Loc.Language == "ar"
                    ? $"اكتمل فحص {succeeded} قائمة، وفشل {errors.Count}."
                    : $"Checked {succeeded} playlists; {errors.Count} failed.");
        }
        finally
        {
            TrackingPlaylistStore.Save(_records);
            OnPropertyChanged(nameof(LastCheckedText));
            OnPropertyChanged(nameof(HasNewVideos));
            IsChecking = false;
            RestorePendingRows(SelectedPlaylist);
        }
    }

    void RestorePendingRows(TrackedPlaylist? item)
    {
        NewVideos.Clear();
        VisibleNewVideos.Clear();
        if (item != null)
            foreach (var entry in item.PendingNewVideos)
            {
                entry.IsSelected = true;
                AddVideoRow(entry);
            }
        AllVideosSelected = NewVideos.Count > 0;
        RefreshVisibleVideos();
        NewVideoCount = item?.NewVideoCount ?? 0;
        OnPropertyChanged(nameof(HasNewVideos));
    }

    void AddVideoRow(EntryInfo entry)
    {
        entry.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(EntryInfo.IsSelected))
            {
                AllVideosSelected = NewVideos.Count > 0 && NewVideos.All(x => x.IsSelected);
                OnPropertyChanged(nameof(AllVideosSelected));
                OnPropertyChanged(nameof(SelectedVideoCount));
                OnPropertyChanged(nameof(HasSelectedVideos));
            }
        };
        NewVideos.Add(entry);
    }

    bool HasPhysicalPlaylistFile(TrackedPlaylist playlist, string videoId, int index, string title)
    {
        var matchingRecords = _manager.Items
            .Where(x => x.VideoId.Equals(videoId, StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (matchingRecords.Any(x => !string.IsNullOrWhiteSpace(x.FilePath) && File.Exists(x.FilePath)))
            return true;

        string root = string.IsNullOrWhiteSpace(playlist.OutputFolder)
            ? (playlist.IsAudio ? WindowsLibraryPaths.AudioFolder : WindowsLibraryPaths.VideoFolder)
            : playlist.OutputFolder;
        string folderName = string.IsNullOrWhiteSpace(playlist.PlaylistFolderName)
            ? playlist.Title : playlist.PlaylistFolderName;

        var folders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void AddFolder(string? path)
        {
            if (string.IsNullOrWhiteSpace(path)) return;
            try { folders.Add(Path.GetFullPath(path)); } catch { }
        }

        // OutputFolder can be either the parent destination or the playlist
        // directory itself, depending on how the playlist was first added.
        // Probe both to avoid treating every existing file as missing.
        AddFolder(root);
        AddFolder(playlist.CreateSubfolder ? Path.Combine(root, Fmt.Sanitize(folderName)) : root);
        foreach (var previousFolder in playlist.PreviousMediaFolders ?? new List<string>())
        {
            AddFolder(previousFolder);
            AddFolder(Path.Combine(previousFolder, Fmt.Sanitize(folderName)));
        }
        foreach (var record in matchingRecords)
            AddFolder(record.OutputFolder);

        string safeTitle = Fmt.Sanitize(title);
        string[] extensions = playlist.IsAudio
            ? new[] { ".mp3", ".m4a", ".opus", ".aac", ".wav", ".flac" }
            : new[] { ".mp4", ".mkv", ".webm", ".mov" };

        foreach (var folder in folders)
        {
            if (!Directory.Exists(folder)) continue;
            try
            {
                foreach (var path in Directory.EnumerateFiles(folder, "*", SearchOption.TopDirectoryOnly))
                {
                    if (!extensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase))
                        continue;

                    string stem = Path.GetFileNameWithoutExtension(path);
                    if (string.Equals(stem, safeTitle, StringComparison.OrdinalIgnoreCase))
                        return true;

                    // The playlist folder is dedicated to this playlist, so its
                    // original numeric prefix is a stronger identity than the title.
                    // YouTube titles can change while the already-downloaded file name
                    // intentionally remains unchanged. Accept any supported zero-padding.
                    int separator = stem.IndexOf(" - ", StringComparison.Ordinal);
                    if (separator > 0
                        && int.TryParse(stem[..separator], out int fileIndex)
                        && fileIndex == index)
                        return true;

                    // Also support older unnumbered files whose title still matches.
                    if (string.Equals(stem, safeTitle, StringComparison.OrdinalIgnoreCase))
                        return true;
                }
            }
            catch { /* Continue checking other known download locations. */ }
        }
        return false;
    }

    async Task CheckPlaylistAsync(TrackedPlaylist item, bool populateSelected)
    {
        var result = await YtDlpService.GetPlaylistMetadataAsync(item.Url, 1000, CancellationToken.None);
        if (result.Entries.Count == 0)
            throw new InvalidOperationException("No available videos were returned for this playlist.");
        
        // Keep the saved numbering aligned with the current playlist position.
        // Older versions could increment this value once per queued entry and drift.
        item.LastPlaylistIndex = result.Entries.Max(x => x.Index > 0 ? x.Index : result.Entries.IndexOf(x) + 1);

        if (!string.IsNullOrWhiteSpace(result.Title)) item.Title = result.Title;
        if (!string.IsNullOrWhiteSpace(result.Channel)) item.Channel = result.Channel;
        if (!string.IsNullOrWhiteSpace(result.Thumbnail))
            item.Thumbnail = result.Thumbnail;
        else if (string.IsNullOrWhiteSpace(item.Thumbnail))
            item.Thumbnail = result.Entries.FirstOrDefault()?.Thumbnail
                ?? YouTubeService.Thumb(result.Entries[0].Id, "hqdefault");

        var known = new HashSet<string>(item.KnownVideoIds, StringComparer.OrdinalIgnoreCase);
        var pending = new HashSet<string>(item.PendingNewVideoIds, StringComparer.OrdinalIgnoreCase);
        var restorePending = new HashSet<string>(item.RestorePendingVideoIds, StringComparer.OrdinalIgnoreCase);
        var currentIds = result.Entries.Select(x => x.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        // A pending item must still belong to the live playlist. Removed/private entries
        // are not retained as phantom downloads in the Tracking inbox.
        pending.IntersectWith(currentIds);

        foreach (var entry in result.Entries)
        {
            // A physical media file is authoritative even when downloads.json has no
            // matching record (for example, files imported from an older installation).
            bool fileExists = HasPhysicalPlaylistFile(item, entry.Id, entry.Index, entry.Title);
            var records = _manager.Items
                .Where(x => x.VideoId.Equals(entry.Id, StringComparison.OrdinalIgnoreCase))
                .ToList();
            bool activeRecord = records.Any(x => x.Status is DownloadStatus.Queued
                or DownloadStatus.Downloading or DownloadStatus.Paused);
            bool completedRecordWithFile = records.Any(x => x.Status == DownloadStatus.Completed
                && !string.IsNullOrWhiteSpace(x.FilePath) && File.Exists(x.FilePath));

            if (fileExists || activeRecord || completedRecordWithFile)
            {
                known.Add(entry.Id);
                pending.Remove(entry.Id);
                restorePending.Remove(entry.Id);
                continue;
            }

            // A historical record without its media file is not a completed download.
            // Re-queue it as missing, retaining its original playlist position.
            known.Remove(entry.Id);
            pending.Add(entry.Id);
            restorePending.Remove(entry.Id);
        }

        item.RestorePendingVideoIds = restorePending.ToList();
        item.KnownVideoIds = known.ToList();

        item.PendingNewVideoIds = pending.ToList();
        var pendingRows = new List<EntryInfo>();
        foreach (var entry in result.Entries)
        {
            int index = entry.Index;
            if (!pending.Contains(entry.Id)) continue;
            pendingRows.Add(new EntryInfo
            {
                Index = index,
                Id = entry.Id,
                Title = string.IsNullOrWhiteSpace(entry.Title) ? "Video " + index : entry.Title,
                Channel = string.IsNullOrWhiteSpace(entry.Channel) ? result.Channel : entry.Channel,
                Duration = entry.Duration,
                QualityText = item.IsAudio ? $"{item.Kbps} kbps" : $"{item.Height}p",
                SizeText = "—",
                Thumb = string.IsNullOrWhiteSpace(entry.Thumbnail)
                    ? YouTubeService.Thumb(entry.Id, "mqdefault") : entry.Thumbnail
            });
        }

        item.PendingNewVideos = pendingRows;
        item.NewVideoCount = item.PendingNewVideoIds.Count;
        item.LastCheckedAt = DateTime.Now;

        // All recovered and newly discovered videos stay in the Tracking inbox.
        // Nothing is queued until the user explicitly chooses Download or Download All.

        if (populateSelected && ReferenceEquals(item, SelectedPlaylist))
        {
            NewVideos.Clear();
            foreach (var entry in pendingRows) AddVideoRow(entry);
            AllVideosSelected = NewVideos.Count > 0;
            RefreshVisibleVideos();
            NewVideoCount = item.NewVideoCount;
            OnPropertyChanged(nameof(HasNewVideos));
        }
        TrackingPlaylistStore.Save(_records);
        OnPropertyChanged(nameof(LastCheckedText));
    }

    [RelayCommand]
    void DownloadNewVideos()
    {
        var item = SelectedPlaylist;
        if (item == null || NewVideos.Count == 0) return;

        var entries = NewVideos.Where(x => x.IsSelected).ToList();
        int queued = QueueNewVideos(item, entries);
        if (queued == 0) return;

        RestorePendingRows(item);
        TrackingPlaylistStore.Save(_records);
        StatusMessage = Loc.Language == "ar"
            ? $"تمت إضافة {queued} فيديو إلى التنزيلات."
            : $"{queued} new video(s) added to Downloads.";
        OnPropertyChanged(nameof(CanDownloadAll));
    }

    [RelayCommand]
    void DownloadAll()
    {
        if (!CanDownloadAll) return;

        int totalQueued = 0;
        int playlistsQueued = 0;
        var alreadyQueuedIds = _manager.Items
            .Where(x => !string.IsNullOrWhiteSpace(x.VideoId)
                && (x.Status is DownloadStatus.Queued or DownloadStatus.Downloading or DownloadStatus.Paused
                    || (x.Status == DownloadStatus.Completed
                        && !string.IsNullOrWhiteSpace(x.FilePath) && File.Exists(x.FilePath))))
            .Select(x => x.VideoId)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var item in Playlists.ToList())
        {
            var entries = item.PendingNewVideos
                .Where(x => !alreadyQueuedIds.Contains(x.Id))
                .ToList();

            // Remove videos that are already present in Downloads, so they are not
            // offered again by Tracking Playlist.
            var alreadyPresent = item.PendingNewVideoIds
                .Where(id => alreadyQueuedIds.Contains(id))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (alreadyPresent.Count > 0)
            {
                item.KnownVideoIds.AddRange(alreadyPresent.Where(id =>
                    !item.KnownVideoIds.Contains(id, StringComparer.OrdinalIgnoreCase)));
                item.PendingNewVideoIds.RemoveAll(id => alreadyPresent.Contains(id));
                item.PendingNewVideos.RemoveAll(video => alreadyPresent.Contains(video.Id));
                item.NewVideoCount = item.PendingNewVideoIds.Count;
            }

            if (entries.Count == 0) continue;

            int queued = QueueNewVideos(item, entries);
            if (queued == 0) continue;

            totalQueued += queued;
            playlistsQueued++;
            foreach (var entry in entries) alreadyQueuedIds.Add(entry.Id);
        }

        TrackingPlaylistStore.Save(_records);
        RestorePendingRows(SelectedPlaylist);
        OnPropertyChanged(nameof(CanDownloadAll));

        StatusMessage = totalQueued == 0
            ? (Loc.Language == "ar"
                ? "لا توجد فيديوهات جديدة جاهزة للتنزيل في قوائم التشغيل."
                : "There are no new videos ready to download in the tracked playlists.")
            : (Loc.Language == "ar"
                ? $"تمت إضافة {totalQueued} فيديو من {playlistsQueued} قائمة تشغيل إلى التنزيلات."
                : $"Added {totalQueued} video(s) from {playlistsQueued} playlist(s) to Downloads.");
    }

    int QueueNewVideos(TrackedPlaylist item, List<EntryInfo> entries)
    {
        if (entries.Count == 0) return 0;

        string root = string.IsNullOrWhiteSpace(item.OutputFolder)
            ? (item.IsAudio ? WindowsLibraryPaths.AudioFolder : WindowsLibraryPaths.VideoFolder) : item.OutputFolder;
        string folderName = string.IsNullOrWhiteSpace(item.PlaylistFolderName) ? item.Title : item.PlaylistFolderName;
        string folder = item.CreateSubfolder ? Path.Combine(root, Fmt.Sanitize(folderName)) : root;
        Directory.CreateDirectory(folder);
        int width = Math.Max(item.NumberWidth, resultWidth(entries.Select(x => x.Index).DefaultIfEmpty(1).Max()));
        string groupId = Guid.NewGuid().ToString("N");
        var downloads = new List<DownloadItem>();
        foreach (var entry in entries)
        {
            int index = Math.Max(1, entry.Index);
            item.LastPlaylistIndex = Math.Max(item.LastPlaylistIndex, index);
            string name = item.NumberItems ? $"{index.ToString().PadLeft(width, '0')} - {entry.Title}" : entry.Title;
            long bytes = item.IsAudio
                ? (long)((entry.Duration?.TotalSeconds ?? 0) * item.Kbps * 125)
                : entry.VideoFormats.Where(x => x.Height <= item.Height).OrderByDescending(x => x.Height).Select(x => x.EstimatedBytes).FirstOrDefault();
            downloads.Add(new DownloadItem
            {
                VideoId = entry.Id, Title = entry.Title, Thumbnail = YouTubeService.Thumb(entry.Id, "mqdefault"),
                Url = "https://www.youtube.com/watch?v=" + entry.Id, IsAudio = item.IsAudio,
                Height = item.Height, Kbps = item.Kbps, Format = item.Format,
                AudioTrackLanguage = item.AudioTrackLanguage, SubtitleTrackLanguage = item.SubtitleTrackLanguage,
                SubtitleFormats = string.IsNullOrWhiteSpace(item.SubtitleFormats) ? "SRT" : item.SubtitleFormats,
                IncludeChapters = item.IncludeChapters, AddThumbnail = item.IsAudio || item.AddThumbnail,
                OutputFolder = folder, FileBaseName = name,
                Details = item.IsAudio ? $"{item.Format} • {item.Kbps}kbps" : $"{item.Format} • {item.Height}p",
                TotalBytes = bytes, PlaylistGroupId = groupId, PlaylistUrl = item.Url, PlaylistTitle = item.Title,
                PlaylistIndex = index, PlaylistCount = entries.Count
            });
        }
        if (downloads.Count > 0) downloads[0].IsPlaylistGroupRepresentative = true;
        foreach (var download in downloads) download.PlaylistCount = downloads.Count;
        _manager.Add(downloads, true, respectAutoStart: false);

        var queuedIds = entries.Select(x => x.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        item.KnownVideoIds.AddRange(queuedIds.Where(id =>
            !item.KnownVideoIds.Contains(id, StringComparer.OrdinalIgnoreCase)));
        item.PendingNewVideoIds.RemoveAll(id => queuedIds.Contains(id));
        item.RestorePendingVideoIds.RemoveAll(id => queuedIds.Contains(id));
        item.PendingNewVideos.RemoveAll(video => queuedIds.Contains(video.Id));
        item.NewVideoCount = item.PendingNewVideoIds.Count;
        return downloads.Count;
    }

    static string EstimateSizeText(TrackedPlaylist playlist, EntryInfo entry)
    {
        if (playlist.IsAudio && entry.Duration.HasValue)
            return Fmt.Bytes((long)(entry.Duration.Value.TotalSeconds * playlist.Kbps * 125));
        var estimate = entry.VideoFormats
            .Where(x => x.Height <= playlist.Height)
            .OrderByDescending(x => x.Height)
            .Select(x => x.EstimatedBytes)
            .FirstOrDefault();
        return estimate > 0 ? Fmt.Bytes(estimate) : "—";
    }

    public bool AddFromDownload(DownloadItem download, IEnumerable<DownloadItem> groupItems)
    {
        if (!download.IsPlaylistRepresentative || string.IsNullOrWhiteSpace(download.PlaylistUrl)) return false;
        var children = groupItems.Where(x => x.IsPlaylist && x.PlaylistGroupId == download.PlaylistGroupId)
            .OrderBy(x => x.PlaylistIndex).ToList();
        if (children.Count == 0) return false;
        var item = new TrackedPlaylist
        {
            Url = download.PlaylistUrl,
            Title = string.IsNullOrWhiteSpace(download.PlaylistTitle) ? download.Title : download.PlaylistTitle,
            Channel = "",
            Thumbnail = download.Thumbnail ?? "",
            KnownVideoIds = children.Select(x => x.VideoId).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
            IsAudio = download.IsAudio,
            Height = download.Height,
            Kbps = download.Kbps,
            Format = download.Format,
            AudioTrackLanguage = download.AudioTrackLanguage,
            SubtitleTrackLanguage = download.SubtitleTrackLanguage,
            IncludeChapters = download.IncludeChapters,
            // The download record already points at the playlist's actual media folder.
            OutputFolder = download.OutputFolder,
            CreateSubfolder = false,
            PlaylistFolderName = string.IsNullOrWhiteSpace(download.PlaylistTitle) ? download.Title : download.PlaylistTitle,
            NumberItems = children.Any(x =>
            {
                int separator = x.FileBaseName.IndexOf(" - ", StringComparison.Ordinal);
                return separator > 0
                    && int.TryParse(x.FileBaseName[..separator], out int number)
                    && number == x.PlaylistIndex;
            }),
            NumberWidth = Math.Max(2, children.Max(x => x.PlaylistIndex).ToString().Length),
            LastPlaylistIndex = children.Max(x => x.PlaylistIndex)
        };
        return Add(item);
    }

    static int resultWidth(int value) => Math.Max(2, value.ToString().Length);

    [RelayCommand]
    void RemoveSelected()
    {
        if (SelectedPlaylist == null) return;
        var old = SelectedPlaylist;
        _records.Remove(old);
        Playlists.Remove(old);
        RefreshVisiblePlaylists();
        SelectedPlaylist = Playlists.FirstOrDefault();
        TrackingPlaylistStore.Save(_records);
        NewVideos.Clear();
        NewVideoCount = SelectedPlaylist?.NewVideoCount ?? 0;
        OnPropertyChanged(nameof(PlaylistCountText));
        OnPropertyChanged(nameof(LastCheckedText));
        OnPropertyChanged(nameof(HasNewVideos));
        OnPropertyChanged(nameof(CanCheckAll));
        OnPropertyChanged(nameof(CanDownloadAll));
    }
}