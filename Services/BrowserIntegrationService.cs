using Microsoft.Win32;
using System.Text.Json;

namespace El3Almey.Services;

public static class BrowserIntegrationService
{
    private const string HostName = "com.el3almey.download_manager";

    public static string GetStatus(string browser)
    {
        try
        {
            var registryPath = GetRegistryPath(browser);
            var manifestPath = GetManifestPath(browser);
            using var key = Registry.CurrentUser.OpenSubKey(registryPath, false);
            var registeredPath = key?.GetValue(null) as string;
            return !string.IsNullOrWhiteSpace(registeredPath)
                && string.Equals(Path.GetFullPath(registeredPath), Path.GetFullPath(manifestPath), StringComparison.OrdinalIgnoreCase)
                && File.Exists(manifestPath)
                && File.Exists(Path.Combine(AppContext.BaseDirectory, "El3AlmeyBrowserHost.exe"))
                ? "Native host registered"
                : "Not registered";
        }
        catch
        {
            return "Status unavailable";
        }
    }

    public static string GetLiveStatus(string browser)
    {
        browser = NormalizeBrowser(browser);
        if (GetStatus(browser) != "Native host registered")
            return "Not registered";

        try
        {
            string heartbeatPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "El3AlmeyDownloadManager",
                "BrowserConnections",
                $"{browser}.heartbeat");

            if (!File.Exists(heartbeatPath)) return "Extension not connected";
            if (!long.TryParse(File.ReadAllText(heartbeatPath).Trim(), out long timestamp))
                return "Extension not connected";

            long age = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - timestamp;
            return age is >= 0 and <= 12000 ? "Connected" : "Extension not connected";
        }
        catch
        {
            return "Status unavailable";
        }
    }

    public static void Connect(string browser, string extensionId)
    {
        browser = NormalizeBrowser(browser);
        extensionId = extensionId?.Trim() ?? string.Empty;
        if (!IsValidExtensionId(extensionId))
            throw new InvalidOperationException("Enter a valid 32-character extension ID (letters a-p only).");

        var baseDirectory = AppContext.BaseDirectory;
        var hostPath = Path.Combine(baseDirectory, "El3AlmeyBrowserHost.exe");
        if (!File.Exists(hostPath))
            throw new FileNotFoundException("The native messaging host executable is missing from the application output. Run dotnet build again; the build now publishes the host automatically. For a packaged installation, reinstall using the Windows Setup package.", hostPath);

        var appPath = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(appPath) || !File.Exists(appPath))
            throw new InvalidOperationException("The application executable path could not be determined.");

        var manifestPath = GetManifestPath(browser);
        var manifest = new
        {
            name = HostName,
            description = "El3Almey Download Manager native messaging host",
            path = Path.GetFullPath(hostPath),
            type = "stdio",
            allowed_origins = new[] { $"chrome-extension://{extensionId}/" }
        };

        File.WriteAllText(manifestPath, JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }));
        File.WriteAllText(Path.Combine(baseDirectory, "app-path.txt"), Path.GetFullPath(appPath));

        using var key = Registry.CurrentUser.CreateSubKey(GetRegistryPath(browser), true);
        if (key is null)
            throw new InvalidOperationException("Windows could not create the browser registration entry.");
        key.SetValue(null, manifestPath, RegistryValueKind.String);
    }

    public static void Disconnect(string browser)
    {
        browser = NormalizeBrowser(browser);
        var registryPath = GetRegistryPath(browser);
        var manifestPath = GetManifestPath(browser);
        string? registeredPath;
        using (var key = Registry.CurrentUser.OpenSubKey(registryPath, true))
            registeredPath = key?.GetValue(null) as string;

        if (!string.IsNullOrWhiteSpace(registeredPath)
            && string.Equals(Path.GetFullPath(registeredPath), Path.GetFullPath(manifestPath), StringComparison.OrdinalIgnoreCase))
        {
            Registry.CurrentUser.DeleteSubKey(registryPath, false);
            if (File.Exists(manifestPath)) File.Delete(manifestPath);
        }
    }

    private static bool IsValidExtensionId(string value) =>
        value.Length == 32 && value.All(character => character is >= 'a' and <= 'p');

    private static string NormalizeBrowser(string browser) =>
        browser.ToLowerInvariant() switch
        {
            "chrome" => "chrome",
            "edge" => "edge",
            _ => throw new ArgumentException("Only Chrome and Microsoft Edge are supported.", nameof(browser))
        };

    private static string GetManifestPath(string browser) =>
        Path.Combine(AppContext.BaseDirectory, $"{HostName}-{NormalizeBrowser(browser)}.json");

    private static string GetRegistryPath(string browser) =>
        NormalizeBrowser(browser) == "chrome"
            ? $@"Software\Google\Chrome\NativeMessagingHosts\{HostName}"
            : $@"Software\Microsoft\Edge\NativeMessagingHosts\{HostName}";
}
