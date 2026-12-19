using System.Diagnostics;
using System.Text;
using System.Text.Json;

internal static class Program
{
    private const int MaxMessageBytes = 1024 * 1024;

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
                if (length <= 0 || length > MaxMessageBytes) return 3;

                byte[] payload = new byte[length];
                await input.ReadExactlyAsync(payload);
                using var document = JsonDocument.Parse(payload);
                var root = document.RootElement;

                string action = root.GetProperty("action").GetString() ?? "";
                string rawUrl = root.GetProperty("url").GetString() ?? "";
                if (!TryNormalizeYouTubeUrl(rawUrl, action, out string normalizedUrl))
                {
                    await WriteResponseAsync(false, "Only supported YouTube video and playlist links are accepted.");
                    continue;
                }

                string baseDirectory = AppContext.BaseDirectory;
                string appPathFile = Path.Combine(baseDirectory, "app-path.txt");
                if (!File.Exists(appPathFile))
                {
                    await WriteResponseAsync(false, "The Download Manager application path is not configured.");
                    continue;
                }

                string appPath = File.ReadAllText(appPathFile).Trim();
                if (!File.Exists(appPath))
                {
                    await WriteResponseAsync(false, "The Download Manager executable could not be found.");
                    continue;
                }

                var start = new ProcessStartInfo(appPath) { UseShellExecute = false };
                start.ArgumentList.Add("--browser-url");
                start.ArgumentList.Add(normalizedUrl);
                start.ArgumentList.Add("--browser-mode");
                start.ArgumentList.Add(action);
                Process.Start(start);
                await WriteResponseAsync(true, "Request sent to El3Almey Download Manager.");
            }
        }
        catch
        {
            return 1;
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
            catch { return ""; }
        }
        return "";
    }

    private static async Task WriteResponseAsync(bool ok, string message)
    {
        byte[] body = JsonSerializer.SerializeToUtf8Bytes(new { ok, message });
        byte[] header = BitConverter.GetBytes(body.Length);
        var output = Console.OpenStandardOutput();
        await output.WriteAsync(header);
        await output.WriteAsync(body);
        await output.FlushAsync();
    }
}
