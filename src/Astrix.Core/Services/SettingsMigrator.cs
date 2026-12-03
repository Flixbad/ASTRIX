using Astrix.Core.Models;

namespace Astrix.Core.Services;

public static class SettingsMigrator
{
    public static AppSettings EnsureLatest(AppSettings settings)
    {
        settings.Version = Math.Max(settings.Version, 5);
        settings.HideDesktopIcons = true;
        settings.AutoOrganizeLive = true;
        settings.GlobalDefaults ??= new GlobalFenceDefaults();
        settings.Updates ??= new UpdateSettings();
        if (string.IsNullOrWhiteSpace(settings.Updates.GitHubOwner))
            settings.Updates.GitHubOwner = "Flixbad";
        if (string.IsNullOrWhiteSpace(settings.Updates.GitHubRepo))
            settings.Updates.GitHubRepo = "ASTRIX";
        if (settings.GridSize < 8) settings.GridSize = 20;

        var folders = EnsureFence(settings, "Dossiers", 40, 400, 420, 320);
        var docs = EnsureFence(settings, "Documents", 430, 60, 360, 320);
        EnsureFence(settings, "Applications", 40, 60, 360, 320);
        EnsureFence(settings, "Médias", 820, 60, 360, 320);

        var downloadsPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            "Downloads");
        var downloads = settings.Fences.FirstOrDefault(f =>
            f.Title.Equals("Téléchargements", StringComparison.OrdinalIgnoreCase));
        if (downloads is null)
        {
            downloads = new FenceDefinition
            {
                Title = "Téléchargements",
                Bounds = new RectD { X = 430, Y = 400, Width = 420, Height = 300 },
                ThemeId = settings.ActiveThemeId,
                PortalPath = Directory.Exists(downloadsPath) ? downloadsPath : null
            }.EnsureDefaults();
            settings.Fences.Add(downloads);
        }
        else
        {
            downloads.EnsureDefaults();
            if (string.IsNullOrWhiteSpace(downloads.PortalPath) && Directory.Exists(downloadsPath))
            {
                downloads.PortalPath = downloadsPath;
            }
        }

        UpsertRule(settings, "Dossiers", "<folder>", folders.Id, folders.ActiveTabId, 1, RuleMatchMode.Pattern);
        UpsertRule(settings, "Catch-all", "*.*", docs.Id, docs.ActiveTabId, 900, RuleMatchMode.Pattern);
        UpsertRule(settings, "Récents (7 jours)", "*.*", docs.Id, docs.ActiveTabId, 50, RuleMatchMode.Recent, 7);

        if (settings.Profiles.Count == 0)
        {
            settings.Profiles =
            [
                DesktopProfile.FromSettings("Travail", "work", settings),
                DesktopProfile.FromSettings("Jeux", "games", settings),
                DesktopProfile.FromSettings("Stream", "stream", settings)
            ];
            settings.ActiveProfileId = settings.Profiles[0].Id;
        }

        return settings;
    }

    private static FenceDefinition EnsureFence(AppSettings settings, string title, double x, double y, double w, double h)
    {
        var fence = settings.Fences.FirstOrDefault(f => f.Title.Equals(title, StringComparison.OrdinalIgnoreCase));
        if (fence is null)
        {
            fence = new FenceDefinition
            {
                Title = title,
                Bounds = new RectD { X = x, Y = y, Width = w, Height = h },
                ThemeId = settings.ActiveThemeId
            }.EnsureDefaults();
            settings.Fences.Add(fence);
        }
        else
        {
            fence.EnsureDefaults();
        }

        return fence;
    }

    private static void UpsertRule(
        AppSettings settings,
        string name,
        string pattern,
        string fenceId,
        string? tabId,
        int priority,
        RuleMatchMode mode,
        double matchValue = 0)
    {
        var existing = settings.Rules.FirstOrDefault(r =>
            r.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

        if (existing is null)
        {
            settings.Rules.Add(new OrganizeRule
            {
                Name = name,
                Pattern = pattern,
                MatchMode = mode,
                MatchValue = matchValue,
                TargetFenceId = fenceId,
                TargetTabId = tabId,
                Priority = priority,
                Enabled = true
            });
            return;
        }

        existing.Name = name;
        existing.Pattern = pattern;
        existing.MatchMode = mode;
        existing.MatchValue = matchValue;
        existing.TargetFenceId = fenceId;
        existing.TargetTabId = tabId;
        existing.Priority = priority;
        existing.Enabled = true;
    }
}
