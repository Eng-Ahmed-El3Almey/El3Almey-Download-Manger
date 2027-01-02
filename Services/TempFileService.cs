namespace El3Almey.Services;

/// <summary>
/// Provides hidden temporary workspaces inside the selected media destination.
/// Video and audio downloads therefore use their respective destination folders.
/// </summary>
internal static class TempFileService
{
    public static string CreateWorkspace(string destinationFolder, Guid itemId)
    {
        if (string.IsNullOrWhiteSpace(destinationFolder))
            throw new DirectoryNotFoundException("The download destination folder is empty.");

        var destination = Path.GetFullPath(destinationFolder);
        Directory.CreateDirectory(destination);
        if (!Directory.Exists(destination))
            throw new DirectoryNotFoundException("The download destination folder could not be created: " + destination);

        // Keep temporary paths short and unique to reduce Windows path-length failures.
        var root = Path.Combine(destination, ".temp");
        Directory.CreateDirectory(root);
        TryHide(root);

        var workspace = Path.Combine(root, itemId.ToString("N"));
        Directory.CreateDirectory(workspace);
        if (!Directory.Exists(workspace))
            throw new DirectoryNotFoundException("The temporary download workspace could not be created: " + workspace);

        TryHide(workspace);
        return workspace;
    }

    public static string GetUniqueDestination(string destinationPath)
    {
        if (!File.Exists(destinationPath)) return destinationPath;

        var directory = Path.GetDirectoryName(destinationPath)!;
        var name = Path.GetFileNameWithoutExtension(destinationPath);
        var extension = Path.GetExtension(destinationPath);
        for (var index = 1; ; index++)
        {
            var candidate = Path.Combine(directory, $"{name} ({index}){extension}");
            if (!File.Exists(candidate)) return candidate;
        }
    }

    public static string MoveToDestination(string sourcePath, string destinationPath)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(destinationPath)!);
        var uniquePath = GetUniqueDestination(destinationPath);
        try
        {
            File.Move(sourcePath, uniquePath);
            return uniquePath;
        }
        catch (IOException) when (File.Exists(sourcePath)
            && !string.Equals(Path.GetPathRoot(Path.GetFullPath(sourcePath)),
                Path.GetPathRoot(Path.GetFullPath(uniquePath)), StringComparison.OrdinalIgnoreCase))
        {
            // Copy only across volumes. On the same volume, preserve the original I/O
            // exception (especially disk-full errors) instead of retrying with a second write.
            File.Copy(sourcePath, uniquePath, false);
            File.Delete(sourcePath);
            return uniquePath;
        }
    }

    public static void TryDeleteWorkspace(string workspace)
    {
        if (string.IsNullOrWhiteSpace(workspace)) return;

        Exception? lastError = null;
        // Windows Defender, thumbnail handlers, and media indexers can briefly keep
        // newly-created files open after yt-dlp exits. Retry before leaving stale data.
        for (var attempt = 0; attempt < 8; attempt++)
        {
            try
            {
                if (Directory.Exists(workspace))
                    Directory.Delete(workspace, recursive: true);

                lastError = null;
                break;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                lastError = ex;
                Thread.Sleep(250);
            }
            catch (Exception ex)
            {
                lastError = ex;
                break;
            }
        }

        if (lastError != null)
        {
            LogCleanupFailure(workspace, lastError);
            return;
        }

        // Only remove the shared .temp root when every parallel download workspace
        // has finished. Never remove another item's active workspace.
        try
        {
            var root = Path.GetDirectoryName(workspace);
            if (root != null && Directory.Exists(root)
                && !Directory.EnumerateFileSystemEntries(root).Any())
            {
                try { Directory.Delete(root); }
                catch (IOException) { /* Another download may have created a workspace. */ }
                catch (UnauthorizedAccessException) { /* Best-effort cleanup. */ }
            }
        }
        catch (Exception ex)
        {
            LogCleanupFailure(workspace, ex);
        }
    }

    static void LogCleanupFailure(string workspace, Exception error)
    {
        try
        {
            var logDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "El3AlmeyDownloadManager", "Logs");
            Directory.CreateDirectory(logDirectory);
            File.AppendAllText(
                Path.Combine(logDirectory, "temp-cleanup.log"),
                $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] Failed to clean temporary workspace: {workspace}{Environment.NewLine}{error}{Environment.NewLine}---{Environment.NewLine}");
        }
        catch
        {
            // Cleanup diagnostics must never interrupt downloads or shutdown.
        }
    }

    static void TryHide(string path)
    {
        try
        {
            if (OperatingSystem.IsWindows())
                File.SetAttributes(path, File.GetAttributes(path) | FileAttributes.Hidden);
        }
        catch
        {
            // Hidden attributes are best-effort; downloads must still work if unsupported.
        }
    }
}
