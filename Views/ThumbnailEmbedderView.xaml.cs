using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Diagnostics;
using System.Globalization;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Text;
using System.Windows;
using System.Windows.Controls;\nusing System.Windows.Data;

namespace El3Almey.Wpf.Views;

public sealed class ThumbnailMediaFile : INotifyPropertyChanged
{
    private bool _isSelected = true;
    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected == value) return;
            _isSelected = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSelected)));
        }
    }
    public event PropertyChangedEventHandler? PropertyChanged;
    public string FilePath { get; init; } = "";
    public string FileName => Path.GetFileName(FilePath);
    public string MediaType => Path.GetExtension(FilePath).TrimStart('.').ToUpperInvariant();
    public string SizeText { get; init; } = "";
    public string Status { get; set; } = "Ready";
}

public partial class ThumbnailEmbedderView : UserControl
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromMinutes(3) };
    private static readonly HashSet<string> VideoExtensions = new(StringComparer.OrdinalIgnoreCase) { ".mp4", ".mkv", ".mov", ".m4v" };
    private static readonly HashSet<string> AudioExtensions = new(StringComparer.OrdinalIgnoreCase) { ".mp3", ".m4a", ".flac" };
    private readonly ObservableCollection<ThumbnailMediaFile> _files = new();
    private CancellationTokenSource? _workCts;
    private bool _outputFolderManuallyChanged;
    private bool _isProcessing;\n    private ICollectionView? _filesView;

    public ThumbnailEmbedderView()
    {
        InitializeComponent();
        _filesView = CollectionViewSource.GetDefaultView(_files);\n        _filesView.Filter = item => IsVisibleForMediaType((ThumbnailMediaFile)item);\n        FilesGrid.ItemsSource = _filesView;
        SourceFolderBox.Text = Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);
        OutputFolderBox.Text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "El3Almey Download Manager Thumbnail");
    }

    private void BrowseSource_Click(object sender, RoutedEventArgs e) => BrowseFolder(SourceFolderBox);
    private void BrowseOutput_Click(object sender, RoutedEventArgs e)
    {
        BrowseFolder(OutputFolderBox);
        _outputFolderManuallyChanged = true;
    }

    private void MediaType_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (MediaTypeBox == null || _isUpdatingMediaFilter) return;
        if (_files.Count > 0) ApplyMediaFilter();
        if (_outputFolderManuallyChanged || OutputFolderBox == null) return;
        string library = MediaTypeBox.SelectedIndex == 2
            ? Environment.GetFolderPath(Environment.SpecialFolder.MyMusic)
            : Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);
        OutputFolderBox.Text = Path.Combine(library, "El3Almey Download Manager Thumbnail");
    }

    private void BrowseFolder(TextBox target)
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog();
        if (Directory.Exists(target.Text)) dialog.InitialDirectory = target.Text;
        if (dialog.ShowDialog() == true) target.Text = dialog.FolderName;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => _workCts?.Cancel();

    private void FileSelection_Changed(object sender, RoutedEventArgs e)
    {
        Dispatcher.BeginInvoke(new Action(UpdateCount), System.Windows.Threading.DispatcherPriority.Background);
    }

    private bool IsVisibleForMediaType(ThumbnailMediaFile file)
    {
        bool isVideo = VideoExtensions.Contains(Path.GetExtension(file.FilePath));
        bool isAudio = AudioExtensions.Contains(Path.GetExtension(file.FilePath));
        return MediaTypeBox == null || (MediaTypeBox.SelectedIndex switch
        {
            1 => isVideo,
            2 => isAudio,
            _ => isVideo || isAudio
        });
    }

    private void ApplyMediaFilter()
    {
        _isUpdatingMediaFilter = true;
        try
        {
            _filesView?.Refresh();
            UpdateCount();
        }
        finally { _isUpdatingMediaFilter = false; }
    }

    private void UpdateCount()
    {
        int total = _files.Count;
        int selected = _files.Count(file => file.IsSelected);
        CountText.Text = $"{total} media files  •  {selected} selected / {total}";
        ProcessButton.IsEnabled = total > 0 && !_isProcessing;
    }

    private void Scan_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!Directory.Exists(SourceFolderBox.Text))
            {
                SetStatus("Select an existing source folder first.");
                return;
            }

            _files.Clear();
            foreach (var file in Directory.EnumerateFiles(SourceFolderBox.Text, "*", SearchOption.AllDirectories)
                         .Where(f => (VideoExtensions.Contains(Path.GetExtension(f)) || AudioExtensions.Contains(Path.GetExtension(f)))
                             && (MediaTypeBox.SelectedIndex == 0
                                 || (MediaTypeBox.SelectedIndex == 1 && VideoExtensions.Contains(Path.GetExtension(f)))
                                 || (MediaTypeBox.SelectedIndex == 2 && AudioExtensions.Contains(Path.GetExtension(f))))
                             && !IsInsideFolder(f, OutputFolderBox.Text)
                             && !Path.GetExtension(f).Equals(".m3u", StringComparison.OrdinalIgnoreCase)
                             && !Path.GetExtension(f).Equals(".m3u8", StringComparison.OrdinalIgnoreCase))
                         .OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
            {
                var info = new FileInfo(file);
                _files.Add(new ThumbnailMediaFile { FilePath = file, SizeText = FormatSize(info.Length) });
            }

            UpdateCount();
            UpdateCount();
            SetStatus(_files.Count == 0 ? "No supported video or audio files were found." : $"Found {_files.Count} media files. Select the files to process.");
        }
        catch (Exception ex) { SetStatus("Scan failed: " + ex.Message); }
    }

    private async void Process_Click(object sender, RoutedEventArgs e)
    {
        string url = UrlBox.Text.Trim();
        string output = OutputFolderBox.Text.Trim();
        var selected = _files.Where(f => f.IsSelected && IsVisibleForMediaType(f)).ToList();
        if (selected.Count == 0) { SetStatus("Select at least one file."); return; }
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || (uri.Host != "youtube.com" && !uri.Host.EndsWith(".youtube.com", StringComparison.OrdinalIgnoreCase) && uri.Host != "youtu.be"))
        { SetStatus("Enter a valid YouTube video or playlist URL."); return; }
        if (string.IsNullOrWhiteSpace(output)) { SetStatus("Choose an output folder."); return; }

        _workCts?.Cancel();
        _workCts = new CancellationTokenSource();
        var token = _workCts.Token;
        _isProcessing = true;
        ScanButton.IsEnabled = ProcessButton.IsEnabled = false;
        CancelButton.Visibility = Visibility.Visible;
        Directory.CreateDirectory(output);
        WorkProgress.IsIndeterminate = true;
        ProgressText.Text = "Preparing";
        SetStatus("Reading YouTube video information...");

        try
        {
            string ytDlp = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "El3AlmeyDownloadManager", "Tools", "yt-dlp.exe");
            string ffmpeg = ResolveFfmpeg();
            if (!File.Exists(ytDlp)) throw new FileNotFoundException("yt-dlp.exe was not found. Start the main application once so its tools can be prepared.", ytDlp);
            if (!File.Exists(ffmpeg)) throw new FileNotFoundException("FFmpeg was not found. Check the application tool setup or Settings.");

            var catalog = await ReadYoutubeEntriesAsync(ytDlp, url, token);
            var entries = catalog.Entries;
            if (entries.Count == 0) throw new InvalidOperationException("No video entries were returned by YouTube.");
            string playlistOutput = output;
            if (catalog.IsPlaylist)
            {
                string folderName = SanitizeFolderName(catalog.PlaylistTitle);
                if (string.IsNullOrWhiteSpace(folderName)) folderName = "YouTube Playlist";
                playlistOutput = Path.Combine(output, folderName);
                Directory.CreateDirectory(playlistOutput);
            }
            WorkProgress.IsIndeterminate = false;
            WorkProgress.Value = 0;
            ProgressText.Text = $"0 / {selected.Count}";

            int completed = 0;
            var usedEntries = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            bool playlistOrderIsReliable = selected.Count == entries.Count;
            for (int fileIndex = 0; fileIndex < selected.Count; fileIndex++)
            {
                var file = selected[fileIndex];
                token.ThrowIfCancellationRequested();
                var match = MatchEntry(file, entries, usedEntries, fileIndex, playlistOrderIsReliable);
                if (match == null)
                {
                    file.Status = "No matching YouTube title";
                    FilesGrid.Items.Refresh();
                    completed++;
                    WorkProgress.Value = completed * 100d / selected.Count;
                    ProgressText.Text = $"{completed} / {selected.Count}";
                    continue;
                }

                try
                {
                    usedEntries.Add(match.Id);
                    file.Status = "Embedding...";
                    SetStatus($"Processing {completed + 1} of {selected.Count}: {file.FileName}");
                    FilesGrid.Items.Refresh();
                    string thumbnail = await DownloadThumbnailAsync(match.Thumbnail, token);
                    try
                    {
                        string destination = GetUniqueOutputPath(playlistOutput, file.FilePath);
                        await EmbedAsync(ffmpeg, file.FilePath, thumbnail, destination, token);
                        file.Status = "Completed";
                    }
                    finally { try { File.Delete(thumbnail); } catch { } }
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    file.Status = "Failed: " + (ex.Message.Length > 170 ? ex.Message[..170] + "..." : ex.Message);
                }

                completed++;
                WorkProgress.Value = completed * 100d / selected.Count;
                ProgressText.Text = $"{completed} / {selected.Count}";
                SetStatus($"Processed {completed} of {selected.Count} files.");
                FilesGrid.Items.Refresh();
            }

            SetStatus($"Finished. {selected.Count(f => f.Status == "Completed")} files completed; {selected.Count(f => f.Status.StartsWith("Failed:", StringComparison.Ordinal))} failed; {selected.Count(f => f.Status.StartsWith("No matching", StringComparison.Ordinal))} unmatched.");
        }
        catch (OperationCanceledException) { SetStatus("Operation cancelled."); }
        catch (Exception ex) { SetStatus("Processing failed: " + ex.Message); }
        finally
        {
            _isProcessing = false;
            WorkProgress.IsIndeterminate = false;
            CancelButton.Visibility = Visibility.Collapsed;
            ScanButton.IsEnabled = true;
            ProcessButton.IsEnabled = _files.Count > 0;
        }
    }

    private sealed record YoutubeEntry(string Id, string Title, string Thumbnail);
    private sealed record YoutubeCatalog(List<YoutubeEntry> Entries, string PlaylistTitle, bool IsPlaylist);

    private static async Task<YoutubeCatalog> ReadYoutubeEntriesAsync(string exe, string url, CancellationToken ct)
    {
        var args = new List<string> { "--dump-single-json", "--no-warnings", "--skip-download", url };
        string json = await RunCaptureAsync(exe, args, ct);
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        var result = new List<YoutubeEntry>();
        bool isPlaylist = root.TryGetProperty("entries", out var entries) && entries.ValueKind == JsonValueKind.Array;
        string playlistTitle = isPlaylist ? GetString(root, "title") : "";

        if (isPlaylist)
        {
            foreach (var item in entries.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object) continue;
                string id = GetString(item, "id");
                string title = GetString(item, "title");
                string thumb = GetString(item, "thumbnail");
                if (id.Length > 0 && thumb.Length > 0) result.Add(new YoutubeEntry(id, title, thumb));
            }
        }
        else
        {
            string id = GetString(root, "id");
            string title = GetString(root, "title");
            string thumb = GetString(root, "thumbnail");
            if (id.Length > 0 && thumb.Length > 0) result.Add(new YoutubeEntry(id, title, thumb));
        }
        return result;
    }

    private static string SanitizeFolderName(string value)
    {
        foreach (char invalid in Path.GetInvalidFileNameChars())
            value = value.Replace(invalid, '_');
        value = Regex.Replace(value, @"\s+", " ").Trim().TrimEnd('.');
        return value.Length > 100 ? value[..100].Trim() : value;
    }

    private static string GetString(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() ?? "" : "";

    private static YoutubeEntry? MatchEntry(ThumbnailMediaFile file, List<YoutubeEntry> entries, HashSet<string> usedEntries, int fileIndex, bool playlistOrderIsReliable)
    {
        string fileName = Path.GetFileNameWithoutExtension(file.FilePath);
        string local = Normalize(fileName);
        var exact = entries.FirstOrDefault(e => !usedEntries.Contains(e.Id) && (Normalize(e.Title) == local || fileName.Contains(e.Id, StringComparison.OrdinalIgnoreCase)));
        if (exact != null) return exact;

        var candidates = entries.Where(e =>
        {
            if (usedEntries.Contains(e.Id)) return false;
            string title = Normalize(e.Title);
            return title.Length >= 8 && (local.Contains(title, StringComparison.Ordinal) || title.Contains(local, StringComparison.Ordinal));
        }).ToList();
        if (candidates.Count == 1) return candidates[0];

        // Many downloaded courses keep the original playlist numbering in filenames (01, 02, ...).
        // Use that stable position only after title matching fails.
        var numberMatch = Regex.Match(fileName, @"^\s*(\d{1,4})\s*[-_.)]");
        if (numberMatch.Success && int.TryParse(numberMatch.Groups[1].Value, out int playlistNumber))
        {
            int index = playlistNumber - 1;
            if (index >= 0 && index < entries.Count && !usedEntries.Contains(entries[index].Id)) return entries[index];
        }

        // If every selected local file corresponds one-to-one with the playlist, retain playlist order.
        if (playlistOrderIsReliable && fileIndex >= 0 && fileIndex < entries.Count && !usedEntries.Contains(entries[fileIndex].Id))
            return entries[fileIndex];

        return null;
    }

    private static string Normalize(string value)
    {
        value = Regex.Replace(value, @"^\s*\d{1,4}\s*[-_.)]+\s*", "");
        value = Regex.Replace(value, @"\[[^\]]*\]|\([^)]*\)", " ");
        value = Regex.Replace(value, @"[^\p{L}\p{N}]+", " ").Trim().ToLowerInvariant();
        return Regex.Replace(value, @"\s+", " ");
    }

    private static async Task<string> DownloadThumbnailAsync(string url, CancellationToken ct)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
            throw new InvalidOperationException("The video thumbnail URL is invalid.");
        string path = Path.Combine(Path.GetTempPath(), "El3AlmeyThumbnail_" + Guid.NewGuid().ToString("N") + ".img");
        using var response = await Http.GetAsync(uri, ct);
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        await using var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        await stream.CopyToAsync(output, ct);
        return path;
    }

    private static async Task EmbedAsync(string ffmpeg, string source, string thumbnail, string destination, CancellationToken ct)
    {
        string ext = Path.GetExtension(source).ToLowerInvariant();
        string jpeg = Path.Combine(Path.GetTempPath(), "El3AlmeyCover_" + Guid.NewGuid().ToString("N") + ".jpg");
        await RunProcessAsync(ffmpeg, new[] { "-y", "-i", thumbnail, "-frames:v", "1", "-q:v", "2", jpeg }, ct);
        try
        {
        var args = new List<string> { "-y", "-i", source, "-i", jpeg, "-map", "0", "-map", "1", "-c", "copy" };
        if (VideoExtensions.Contains(ext))
        {
            if (ext == ".mp4" || ext == ".m4v" || ext == ".mov")
            {
                args.AddRange(new[] { "-disposition:v:1", "attached_pic", "-metadata:s:v:1", "title=Cover", "-metadata:s:v:1", "comment=Cover (front)" });
            }
            else if (ext == ".mkv")
            {
                args = new List<string> { "-y", "-i", source, "-map", "0", "-c", "copy", "-attach", jpeg,
                    "-metadata:s:t", "mimetype=image/jpeg", "-metadata:s:t", "filename=cover.jpg" };
            }
            else
            {
                throw new NotSupportedException($"Thumbnail attachment is not supported for {ext} containers.");
            }
        }
        else if (AudioExtensions.Contains(ext))
        {
            if (ext is ".mp3" or ".m4a" or ".flac")
                args.AddRange(new[] { "-disposition:v:0", "attached_pic", "-metadata:s:v:0", "title=Album cover", "-metadata:s:v:0", "comment=Cover (front)" });
            else
                throw new NotSupportedException($"Embedded artwork is not supported for {ext} audio files.");
        }
        else throw new NotSupportedException("Unsupported media format.");

        if (ext != ".mkv") args.AddRange(new[] { VideoExtensions.Contains(ext) ? "-c:v:1" : "-c:v:0", "mjpeg" });
        args.Add(destination);
        await RunProcessAsync(ffmpeg, args, ct);
        }
        finally { try { File.Delete(jpeg); } catch { } }
    }

    private static string ResolveFfmpeg()
    {
        string custom = El3Almey.Services.SettingsStore.Current.FfmpegPath ?? "";
        if (File.Exists(custom)) return custom;
        if (Directory.Exists(custom))
        {
            string candidate = Path.Combine(custom, "ffmpeg.exe");
            if (File.Exists(candidate)) return candidate;
            candidate = Path.Combine(custom, "bin", "ffmpeg.exe");
            if (File.Exists(candidate)) return candidate;
        }
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "El3AlmeyDownloadManager", "Tools", "ffmpeg", "bin", "ffmpeg.exe");
    }

    private static string GetUniqueOutputPath(string outputFolder, string source)
    {
        string name = Path.GetFileNameWithoutExtension(source);
        string ext = Path.GetExtension(source);
        string candidate = Path.Combine(outputFolder, name + ext);
        if (File.Exists(candidate)) throw new IOException($"Output already exists; skipped to avoid overwriting: {Path.GetFileName(candidate)}");
        return candidate;
    }

    private static bool IsInsideFolder(string file, string folder)
    {
        if (string.IsNullOrWhiteSpace(folder)) return false;
        try
        {
            string root = Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            return Path.GetFullPath(file).StartsWith(root, StringComparison.OrdinalIgnoreCase);
        }
        catch { return false; }
    }

    private static string FormatSize(long bytes) => bytes < 1024 * 1024
        ? $"{bytes / 1024d:0.0} KB" : $"{bytes / 1048576d:0.0} MB";

    private void OpenOutput_Click(object sender, RoutedEventArgs e)
    {
        string path = OutputFolderBox.Text.Trim();
        if (Directory.Exists(path)) Process.Start(new ProcessStartInfo("explorer.exe", path) { UseShellExecute = true });
        else SetStatus("The output folder does not exist yet.");
    }

    private static async Task<string> RunCaptureAsync(string exe, IEnumerable<string> args, CancellationToken ct)
    {
        var start = new ProcessStartInfo(exe) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var arg in args) start.ArgumentList.Add(arg);
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Could not start yt-dlp.");
        var stdoutTask = process.StandardOutput.ReadToEndAsync(ct);
        var stderrTask = process.StandardError.ReadToEndAsync(ct);
        await process.WaitForExitAsync(ct);
        await Task.WhenAll(stdoutTask, stderrTask);
        string stdout = await stdoutTask;
        string stderr = await stderrTask;
        if (process.ExitCode != 0) throw new InvalidOperationException(string.IsNullOrWhiteSpace(stderr) ? "yt-dlp failed." : stderr.Trim());
        return stdout;
    }

    private static async Task RunProcessAsync(string exe, IEnumerable<string> args, CancellationToken ct)
    {
        var start = new ProcessStartInfo(exe) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var arg in args) start.ArgumentList.Add(arg);
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Could not start FFmpeg.");
        var stdoutTask = process.StandardOutput.ReadToEndAsync(ct);
        var stderrTask = process.StandardError.ReadToEndAsync(ct);
        await process.WaitForExitAsync(ct);
        await Task.WhenAll(stdoutTask, stderrTask);
        string stderr = await stderrTask;
        if (process.ExitCode != 0)
        {
            string[] lines = stderr.Split(new[] { "\\r\\n", "\\n" }, StringSplitOptions.RemoveEmptyEntries);
            string details = string.Join(" | ", lines.TakeLast(2));
            if (details.Length > 220) details = details[^220..];
            throw new InvalidOperationException(string.IsNullOrWhiteSpace(details) ? "FFmpeg failed to process this file." : details);
        }
    }

    private void SetStatus(string message) => StatusText.Text = message;
}
