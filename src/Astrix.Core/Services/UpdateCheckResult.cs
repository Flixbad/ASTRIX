namespace Astrix.Core.Services;

public sealed class UpdateCheckResult
{
    public bool Success { get; init; }
    public string Message { get; init; } = "";
    public bool UpdateAvailable { get; init; }
    public string? LatestVersion { get; init; }
    public string? DownloadUrl { get; init; }
    public string? ReleaseNotes { get; init; }
    public string? AssetName { get; init; }

    public static UpdateCheckResult OkUpToDate(string version) => new()
    {
        Success = true,
        UpdateAvailable = false,
        LatestVersion = version,
        Message = $"ASTRIX est à jour (v{version})."
    };

    public static UpdateCheckResult OkAvailable(string version, string url, string asset, string? notes) => new()
    {
        Success = true,
        UpdateAvailable = true,
        LatestVersion = version,
        DownloadUrl = url,
        AssetName = asset,
        ReleaseNotes = notes,
        Message = $"Nouvelle version disponible : v{version}."
    };

    public static UpdateCheckResult Fail(string message) => new()
    {
        Success = false,
        Message = message
    };
}
