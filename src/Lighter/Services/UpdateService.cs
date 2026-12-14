using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Windows;

namespace Lighter.Services;

public sealed record UpdateInfo(Version Version, string Tag, string? DownloadUrl, string? ChecksumUrl, string ReleaseUrl);

public static class UpdateService
{
    private const string LatestReleaseApi = "https://api.github.com/repos/hkaiman/lighter/releases/latest";
    private const string AssetName = "Lighter.exe";

    private static readonly HttpClient Http = CreateHttpClient();

    public static Version CurrentVersion =>
        Assembly.GetExecutingAssembly().GetName().Version ?? new Version(1, 0, 0);

    public static async Task<UpdateInfo?> CheckAsync(CancellationToken cancellationToken = default)
    {
        using var response = await Http.GetAsync(LatestReleaseApi, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return null;
        }

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        var root = document.RootElement;

        var tag = root.TryGetProperty("tag_name", out var tagElement)
            ? tagElement.GetString() ?? string.Empty
            : string.Empty;

        var versionText = tag.TrimStart('v', 'V');
        if (!Version.TryParse(versionText, out var version))
        {
            return null;
        }

        if (version <= CurrentVersion)
        {
            return null;
        }

        string? downloadUrl = null;
        string? checksumUrl = null;
        if (root.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
        {
            foreach (var asset in assets.EnumerateArray())
            {
                var name = asset.TryGetProperty("name", out var nameElement) ? nameElement.GetString() : null;

                if (string.Equals(name, AssetName, StringComparison.OrdinalIgnoreCase)
                    && asset.TryGetProperty("browser_download_url", out var urlElement))
                {
                    downloadUrl = urlElement.GetString();
                }
                else if (string.Equals(name, AssetName + ".sha256", StringComparison.OrdinalIgnoreCase)
                         && asset.TryGetProperty("browser_download_url", out var checksumElement))
                {
                    checksumUrl = checksumElement.GetString();
                }

                if (downloadUrl is not null && checksumUrl is not null)
                {
                    break;
                }
            }
        }

        var releaseUrl = root.TryGetProperty("html_url", out var htmlElement)
            ? htmlElement.GetString() ?? "https://github.com/hkaiman/lighter/releases"
            : "https://github.com/hkaiman/lighter/releases";

        return new UpdateInfo(version, tag, downloadUrl, checksumUrl, releaseUrl);
    }

    public static async Task<string> DownloadAsync(UpdateInfo update, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(update.DownloadUrl))
        {
            throw new InvalidOperationException("This release does not include a downloadable Lighter.exe.");
        }

        var directory = Path.Combine(Path.GetTempPath(), "Lighter", "updates");
        Directory.CreateDirectory(directory);

        var path = Path.Combine(directory, $"Lighter-{update.Version}.exe");

        try
        {
            await using (var target = File.Create(path))
            {
                using var response = await Http.GetAsync(update.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
                response.EnsureSuccessStatusCode();
                await response.Content.CopyToAsync(target, cancellationToken);
            }

            var actual = await ComputeSha256Async(path, cancellationToken);
            var expected = await GetExpectedChecksumAsync(update, cancellationToken);

            if (string.IsNullOrWhiteSpace(expected))
            {
                throw new InvalidDataException("This release does not publish a SHA-256 checksum, so the automatic install was refused.");
            }

            if (!string.Equals(expected, actual, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException("The update checksum does not match.");
            }

            var currentPath = Environment.ProcessPath;
            var currentSignature = string.IsNullOrWhiteSpace(currentPath)
                ? SignatureState.Unsigned
                : SignatureVerifier.Inspect(currentPath);
            var updateSignature = SignatureVerifier.Inspect(path);

            if (!SignatureVerifier.IsUpdateSignatureAcceptable(currentSignature, updateSignature))
            {
                throw new InvalidDataException("The update is not signed by the same publisher.");
            }

            return path;
        }
        catch
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch
            {
                // best-effort cleanup
            }

            throw;
        }
    }

    private static async Task<string?> GetExpectedChecksumAsync(UpdateInfo update, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(update.ChecksumUrl))
        {
            return null;
        }

        var text = await Http.GetStringAsync(update.ChecksumUrl, cancellationToken);
        var token = text.Trim().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        return token?.TrimStart('*');
    }

    private static async Task<string> ComputeSha256Async(string path, CancellationToken cancellationToken)
    {
        await using var stream = File.OpenRead(path);
        using var sha = SHA256.Create();
        var hash = await sha.ComputeHashAsync(stream, cancellationToken);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    public static void ApplyAndRestart(string downloadedExecutable)
    {
        var current = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(current)
            || !Path.GetFileName(current).Equals("Lighter.exe", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("The running executable cannot be replaced.");
        }

        var scriptPath = Path.Combine(Path.GetTempPath(), "Lighter", $"apply-update-{Guid.NewGuid():N}.cmd");
        Directory.CreateDirectory(Path.GetDirectoryName(scriptPath)!);

        var target = EscapeForBatch(current);
        var source = EscapeForBatch(downloadedExecutable);
        var pid = Environment.ProcessId;

        var script = $"""
@echo off
setlocal
set "TARGET={target}"
set "SOURCE={source}"
:wait
tasklist /FI "PID eq {pid}" 2>NUL | find "{pid}" >NUL
if not errorlevel 1 (
    timeout /t 1 /nobreak >NUL
    goto wait
)
if exist "%TARGET%.old" del /F /Q "%TARGET%.old" >NUL
if exist "%TARGET%" move /Y "%TARGET%" "%TARGET%.old" >NUL
copy /Y "%SOURCE%" "%TARGET%" >NUL
if errorlevel 1 (
    if exist "%TARGET%.old" move /Y "%TARGET%.old" "%TARGET%" >NUL
    start "" "%TARGET%"
    del /F /Q "%~f0" >NUL
    exit /b 1
)
start "" "%TARGET%"
timeout /t 8 /nobreak >NUL
tasklist /FI "IMAGENAME eq Lighter.exe" 2>NUL | find /I "Lighter.exe" >NUL
if errorlevel 1 (
    taskkill /F /IM Lighter.exe >NUL 2>&1
    if exist "%TARGET%.old" move /Y "%TARGET%.old" "%TARGET%" >NUL
    start "" "%TARGET%"
) else (
    if exist "%TARGET%.old" del /F /Q "%TARGET%.old" >NUL
)
del /F /Q "%~f0" >NUL
""";

        File.WriteAllText(scriptPath, script);

        Process.Start(new ProcessStartInfo
        {
            FileName = "cmd.exe",
            Arguments = $"/c \"{scriptPath}\"",
            CreateNoWindow = true,
            UseShellExecute = false,
            WindowStyle = ProcessWindowStyle.Hidden
        });

        Application.Current?.Shutdown();
    }

    private static HttpClient CreateHttpClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Lighter-App");
        return client;
    }

    private static string EscapeForBatch(string path) => path.Replace("%", "%%");
}


