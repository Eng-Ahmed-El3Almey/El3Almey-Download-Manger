using System.IO.Compression;
using System.Text.Json;
using El3Almey.ViewModels;

namespace El3Almey.Services;

public sealed class BackupManifest
{
    public int FormatVersion { get; set; } = 1;
    public string Application { get; set; } = "El3Almey Download Manager";
    public string CreatedAtUtc { get; set; } = DateTime.UtcNow.ToString("O");
    public List<string> Contents { get; set; } = new();
}

public sealed class BackupSelection
{
    public bool Settings { get; set; } = true;
    public bool Database { get; set; } = true;
    public bool Tracking { get; set; } = true;
    public bool PartialDownloads { get; set; } = true;
    public bool Logs { get; set; } = true;
}

public enum BackupImportMode { Merge, Replace }

public static class BackupService
{
    const string ManifestPath = "backup-manifest.json";
    static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public static async Task ExportAsync(string destination, BackupSelection selection, IReadOnlyCollection<DownloadRecord> downloads, CancellationToken cancellationToken = default)
    {
        if (!selection.Settings && !selection.Database && !selection.Tracking && !selection.PartialDownloads && !selection.Logs)
            throw new InvalidOperationException("Select at least one category to export.");

        var manifest = new BackupManifest();
        await using var output = new FileStream(destination, FileMode.Create, FileAccess.ReadWrite, FileShare.None, 81920, useAsync: true);
        using (var archive = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
        {
            if (selection.Settings)
            {
                AddText(archive, "settings/settings.json", JsonSerializer.Serialize(SettingsStore.Current, JsonOptions));
                manifest.Contents.Add("settings");
            }
            if (selection.Database)
            {
                AddText(archive, "database/downloads.json", JsonSerializer.Serialize(downloads, JsonOptions));
                manifest.Contents.Add("database");
            }
            if (selection.Tracking)
            {
                var trackingPath = Path.Combine(SettingsStore.DataDir, "tracked-playlists.json");
                if (File.Exists(trackingPath)) AddFile(archive, trackingPath, "tracking/tracked-playlists.json");
                else AddText(archive, "tracking/tracked-playlists.json", "[]");
                manifest.Contents.Add("tracking");
            }
            if (selection.PartialDownloads)
            {
                int copied = 0;
                foreach (var item in downloads.Where(x => x.Status != DownloadStatus.Completed && x.Id != Guid.Empty))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (string.IsNullOrWhiteSpace(item.OutputFolder)) continue;
                    var workspace = Path.Combine(item.OutputFolder, ".temp", item.Id.ToString("N"));
                    if (!Directory.Exists(workspace)) continue;
                    foreach (var file in Directory.EnumerateFiles(workspace, "*", SearchOption.AllDirectories))
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        var relative = Path.GetRelativePath(workspace, file).Replace('\\', '/');
                        AddFile(archive, file, $"partials/{item.Id:N}/{relative}");
                        copied++;
                    }
                }
                AddText(archive, "partials/index.json", JsonSerializer.Serialize(new { Files = copied }, JsonOptions));
                manifest.Contents.Add("partial-downloads");
            }
            if (selection.Logs)
            {
                AddLogs(archive);
                manifest.Contents.Add("logs");
            }
            AddText(archive, ManifestPath, JsonSerializer.Serialize(manifest, JsonOptions));
        }
        await output.FlushAsync(cancellationToken);
    }

    public static async Task ImportAsync(string source, string destinationFolder, BackupImportMode mode, CancellationToken cancellationToken = default)
    {
        using var archive = ZipFile.OpenRead(source);
        var manifestEntry = archive.GetEntry(ManifestPath) ?? throw new InvalidDataException("This file is not a valid El3Almey backup.");
        var manifest = JsonSerializer.Deserialize<BackupManifest>(await ReadTextAsync(manifestEntry, cancellationToken))
            ?? throw new InvalidDataException("The backup manifest is invalid.");
        if (manifest.FormatVersion != 1 || manifest.Application != "El3Almey Download Manager")
            throw new InvalidDataException("This backup was created by an unsupported application version.");

        Directory.CreateDirectory(destinationFolder);
        var settingsEntry = archive.GetEntry("settings/settings.json");
        var downloadsEntry = archive.GetEntry("database/downloads.json");
        var trackingEntry = archive.GetEntry("tracking/tracked-playlists.json");

        var importedDownloads = downloadsEntry == null ? null
            : JsonSerializer.Deserialize<List<DownloadRecord>>(await ReadTextAsync(downloadsEntry, cancellationToken));
        var importedTracking = trackingEntry == null ? null
            : JsonSerializer.Deserialize<List<TrackedPlaylist>>(await ReadTextAsync(trackingEntry, cancellationToken));

        var currentDownloadsPath = Path.Combine(SettingsStore.DataDir, "downloads.json");
        var currentDownloads = mode == BackupImportMode.Merge && File.Exists(currentDownloadsPath)
            ? JsonSerializer.Deserialize<List<DownloadRecord>>(await File.ReadAllTextAsync(currentDownloadsPath, cancellationToken)) ?? new()
            : new List<DownloadRecord>();
        var currentTracking = mode == BackupImportMode.Merge ? TrackingPlaylistStore.Load() : new List<TrackedPlaylist>();
        var acceptedIds = new HashSet<Guid>();

        if (importedDownloads != null)
        {
            foreach (var item in importedDownloads)
            {
                item.OutputFolder = destinationFolder;
                item.FilePath = "";
                if (item.Status == DownloadStatus.Completed)
                {
                    item.Status = DownloadStatus.Failed;
                    item.Progress = 0;
                    item.Error = "The completed media file was not included in this backup. Retry the download to restore it on this device.";
                }
                else if (item.Status is DownloadStatus.Downloading or DownloadStatus.Queued)
                    item.Status = DownloadStatus.Paused;
                item.Progress = Math.Clamp(item.Progress, 0, 99.9);
            }

            if (mode == BackupImportMode.Merge)
            {
                var existingIds = currentDownloads.Select(x => x.Id).ToHashSet();
                foreach (var item in importedDownloads)
                    if (existingIds.Add(item.Id)) { currentDownloads.Add(item); acceptedIds.Add(item.Id); }
            }
            else
            {
                currentDownloads = importedDownloads;
                foreach (var item in importedDownloads) acceptedIds.Add(item.Id);
            }
        }

        if (importedTracking != null)
        {
            if (mode == BackupImportMode.Merge)
            {
                var urls = currentTracking.Select(x => NormalizeUrl(x.Url)).ToHashSet(StringComparer.OrdinalIgnoreCase);
                foreach (var playlist in importedTracking)
                    if (urls.Add(NormalizeUrl(playlist.Url))) { playlist.OutputFolder = destinationFolder; currentTracking.Add(playlist); }
            }
            else
            {
                currentTracking = importedTracking;
                foreach (var playlist in currentTracking) playlist.OutputFolder = destinationFolder;
            }
        }

        var safetySnapshot = CreateSafetySnapshot();
        try
        {
            if (mode == BackupImportMode.Replace && (settingsEntry != null || importedDownloads != null))
            {
                var settings = settingsEntry != null
                    ? JsonSerializer.Deserialize<AppSettings>(await ReadTextAsync(settingsEntry, cancellationToken))
                        ?? throw new InvalidDataException("The settings data in this backup is invalid.")
                    : SettingsStore.Current;
                settings.DownloadFolder = destinationFolder;
                settings.AudioDownloadFolder = destinationFolder;
                settings.WindowsLibrariesDefaultsApplied = true;
                if (!string.IsNullOrWhiteSpace(settings.FfmpegPath)
                    && !File.Exists(settings.FfmpegPath) && !Directory.Exists(settings.FfmpegPath))
                    settings.FfmpegPath = "";
                Directory.CreateDirectory(SettingsStore.DataDir);
                await File.WriteAllTextAsync(Path.Combine(SettingsStore.DataDir, "settings.json"), JsonSerializer.Serialize(settings, JsonOptions), cancellationToken);
            }
            if (importedDownloads != null)
            {
                Directory.CreateDirectory(SettingsStore.DataDir);
                await File.WriteAllTextAsync(currentDownloadsPath, JsonSerializer.Serialize(currentDownloads, JsonOptions), cancellationToken);
            }
            if (importedTracking != null) TrackingPlaylistStore.Save(currentTracking);

            if (manifest.Contents.Contains("partial-downloads"))
                await RestorePartialsAsync(archive, destinationFolder, acceptedIds, cancellationToken);
            if (manifest.Contents.Contains("logs")) RestoreLogs(archive);
        }
        catch
        {
            RestoreSafetySnapshot(safetySnapshot);
            throw;
        }
    }

    static string CreateSafetySnapshot()
    {
        var folder = Path.Combine(SettingsStore.DataDir, "restore-safety-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
        Directory.CreateDirectory(folder);
        foreach (var name in new[] { "settings.json", "downloads.json", "tracked-playlists.json" })
        {
            var source = Path.Combine(SettingsStore.DataDir, name);
            if (File.Exists(source)) File.Copy(source, Path.Combine(folder, name), overwrite: true);
        }
        return folder;
    }

    static void RestoreSafetySnapshot(string folder)
    {
        foreach (var name in new[] { "settings.json", "downloads.json", "tracked-playlists.json" })
        {
            var saved = Path.Combine(folder, name);
            var target = Path.Combine(SettingsStore.DataDir, name);
            if (File.Exists(saved)) File.Copy(saved, target, overwrite: true);
            else if (File.Exists(target)) File.Delete(target);
        }
    }

    static async Task RestorePartialsAsync(ZipArchive archive, string destinationFolder, HashSet<Guid> acceptedIds, CancellationToken ct)
    {
        foreach (var entry in archive.Entries.Where(x => x.FullName.StartsWith("partials/", StringComparison.OrdinalIgnoreCase)))
        {
            ct.ThrowIfCancellationRequested();
            var parts = entry.FullName.Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 3 || !Guid.TryParseExact(parts[1], "N", out var id) || !acceptedIds.Contains(id)) continue;
            var relative = Path.Combine(parts.Skip(2).ToArray());
            var root = Path.GetFullPath(Path.Combine(destinationFolder, ".temp", id.ToString("N")));
            var target = Path.GetFullPath(Path.Combine(root, relative));
            if (!target.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) continue;
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            await using var input = entry.Open();
            await using var output = new FileStream(target, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true);
            await input.CopyToAsync(output, ct);
        }
    }

    static void AddLogs(ZipArchive archive)
    {
        var data = SettingsStore.DataDir;
        foreach (var name in new[] { "crash.log", "download-manager.log", "subtitle-warnings.log" })
        {
            var path = Path.Combine(data, name);
            if (File.Exists(path)) AddFile(archive, path, "logs/root/" + name);
        }
        var logs = Path.Combine(data, "logs");
        if (Directory.Exists(logs))
            foreach (var file in Directory.EnumerateFiles(logs, "*", SearchOption.AllDirectories))
                AddFile(archive, file, "logs/" + Path.GetRelativePath(logs, file).Replace('\\', '/'));
    }

    static void RestoreLogs(ZipArchive archive)
    {
        var root = Path.GetFullPath(Path.Combine(SettingsStore.DataDir, "logs"));
        foreach (var entry in archive.Entries.Where(x => x.FullName.StartsWith("logs/", StringComparison.OrdinalIgnoreCase) && !x.FullName.EndsWith('/')))
        {
            var relativeParts = entry.FullName.Split('/').Skip(1).ToArray();
            var targetRoot = relativeParts.Length > 1 && relativeParts[0] == "root" ? SettingsStore.DataDir : root;
            var relative = Path.Combine(relativeParts.Skip(relativeParts.Length > 1 && relativeParts[0] == "root" ? 1 : 0).ToArray());
            var target = Path.GetFullPath(Path.Combine(targetRoot, relative));
            var safeRoot = Path.GetFullPath(targetRoot) + Path.DirectorySeparatorChar;
            if (!target.StartsWith(safeRoot, StringComparison.OrdinalIgnoreCase)) continue;
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            entry.ExtractToFile(target, overwrite: true);
        }
    }

    static string NormalizeUrl(string? url) => (url ?? "").Trim().TrimEnd('/');

    static async Task<string> ReadTextAsync(ZipArchiveEntry entry, CancellationToken ct)
    {
        await using var stream = entry.Open();
        using var reader = new StreamReader(stream);
        return await reader.ReadToEndAsync(ct);
    }

    static void AddText(ZipArchive archive, string name, string content)
    {
        var entry = archive.CreateEntry(name, CompressionLevel.Optimal);
        using var writer = new StreamWriter(entry.Open());
        writer.Write(content);
    }

    static void AddFile(ZipArchive archive, string path, string entryName)
        => archive.CreateEntryFromFile(path, entryName.Replace('\\', '/'), CompressionLevel.Optimal);
}
