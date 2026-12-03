using System.Diagnostics;
using System.Net.Http.Headers;
using System.Text.Json;
using Astrix.Core.Models;

namespace Astrix.Core.Services;

public sealed class AppUpdateService
{
    private static readonly HttpClient Http = CreateClient();
    private readonly UpdateSettings _settings;

    public AppUpdateService(UpdateSettings settings)
    {
        _settings = settings;
    }

    public async Task<UpdateCheckResult> CheckForUpdatesAsync(CancellationToken ct = default)
    {
        var owner = string.IsNullOrWhiteSpace(_settings.GitHubOwner) ? "Flixbad" : _settings.GitHubOwner.Trim();
        var repo = string.IsNullOrWhiteSpace(_settings.GitHubRepo) ? "ASTRIX" : _settings.GitHubRepo.Trim();
        var url = $"https://api.github.com/repos/{owner}/{repo}/releases/latest";

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
            request.Headers.UserAgent.ParseAdd("ASTRIX-Updater");
            if (!string.IsNullOrWhiteSpace(_settings.GitHubToken))
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _settings.GitHubToken.Trim());
            }

            using var response = await Http.SendAsync(request, ct).ConfigureAwait(false);
            if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
            {
                return UpdateCheckResult.Fail(
                    "Aucune release trouvée. Pour un dépôt privé, ajoute un token GitHub (scope repo) dans Paramètres → À propos.");
            }

            if (!response.IsSuccessStatusCode)
            {
                var body = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
                return UpdateCheckResult.Fail($"GitHub a répondu {(int)response.StatusCode}. {Trim(body, 180)}");
            }

            await using var stream = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct).ConfigureAwait(false);
            var root = doc.RootElement;

            var tag = root.TryGetProperty("tag_name", out var tagEl) ? tagEl.GetString() : null;
            if (string.IsNullOrWhiteSpace(tag))
                return UpdateCheckResult.Fail("Release GitHub sans tag_name.");

            var latest = AppVersion.Parse(tag).ToString();
            var current = AppVersion.Current;
            if (!AppVersion.IsNewer(tag, current))
                return UpdateCheckResult.OkUpToDate(current);

            if (!root.TryGetProperty("assets", out var assets) || assets.ValueKind != JsonValueKind.Array)
                return UpdateCheckResult.Fail("Release sans assets. Publie ASTRIX-Setup-x.y.z.exe sur GitHub Releases.");

            JsonElement? setup = null;
            foreach (var asset in assets.EnumerateArray())
            {
                var name = asset.TryGetProperty("name", out var n) ? n.GetString() : null;
                if (name is null) continue;
                if (name.StartsWith("ASTRIX-Setup-", StringComparison.OrdinalIgnoreCase)
                    && name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                {
                    setup = asset;
                    break;
                }
            }

            if (setup is null)
                return UpdateCheckResult.Fail("Aucun installateur ASTRIX-Setup-*.exe dans la dernière release.");

            var assetName = setup.Value.GetProperty("name").GetString() ?? "ASTRIX-Setup.exe";
            var downloadUrl = setup.Value.TryGetProperty("browser_download_url", out var dl)
                ? dl.GetString()
                : null;
            if (string.IsNullOrWhiteSpace(downloadUrl))
                return UpdateCheckResult.Fail("URL de téléchargement manquante pour l’installateur.");

            var notes = root.TryGetProperty("body", out var bodyEl) ? bodyEl.GetString() : null;
            return UpdateCheckResult.OkAvailable(latest, downloadUrl, assetName, notes);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            return UpdateCheckResult.Fail($"Vérification impossible : {ex.Message}");
        }
    }

    public async Task<string> DownloadInstallerAsync(
        UpdateCheckResult update,
        IProgress<double>? progress = null,
        CancellationToken ct = default)
    {
        if (!update.UpdateAvailable || string.IsNullOrWhiteSpace(update.DownloadUrl))
            throw new InvalidOperationException("Aucune mise à jour à télécharger.");

        var fileName = string.IsNullOrWhiteSpace(update.AssetName)
            ? $"ASTRIX-Setup-{update.LatestVersion}.exe"
            : update.AssetName;
        var target = Path.Combine(Path.GetTempPath(), fileName);

        using var request = new HttpRequestMessage(HttpMethod.Get, update.DownloadUrl);
        request.Headers.UserAgent.ParseAdd("ASTRIX-Updater");
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/octet-stream"));
        if (!string.IsNullOrWhiteSpace(_settings.GitHubToken))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _settings.GitHubToken.Trim());
        }

        using var response = await Http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct)
            .ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        var total = response.Content.Headers.ContentLength ?? -1L;
        await using var input = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        await using var output = File.Create(target);

        var buffer = new byte[81920];
        long readTotal = 0;
        int read;
        while ((read = await input.ReadAsync(buffer, ct).ConfigureAwait(false)) > 0)
        {
            await output.WriteAsync(buffer.AsMemory(0, read), ct).ConfigureAwait(false);
            readTotal += read;
            if (total > 0)
                progress?.Report(readTotal / (double)total);
        }

        progress?.Report(1);
        return target;
    }

    public static void LaunchInstallerAndExit(string installerPath, Action exitApp)
    {
        if (!File.Exists(installerPath))
            throw new FileNotFoundException("Installateur introuvable.", installerPath);

        Process.Start(new ProcessStartInfo
        {
            FileName = installerPath,
            UseShellExecute = true
        });
        exitApp();
    }

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("ASTRIX-Updater");
        return client;
    }

    private static string Trim(string? value, int max)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";
        var oneLine = value.Replace('\r', ' ').Replace('\n', ' ').Trim();
        return oneLine.Length <= max ? oneLine : oneLine[..max] + "…";
    }
}
