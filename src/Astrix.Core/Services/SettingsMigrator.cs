using Astrix.Core.Models;

namespace Astrix.Core.Services;

public static class SettingsMigrator
{
    public static AppSettings EnsureLatest(AppSettings settings)
    {
        settings.Version = Math.Max(settings.Version, 3);
        settings.HideDesktopIcons = true;
        settings.AutoOrganizeLive = true;

        var folders = settings.Fences.FirstOrDefault(f =>
            f.Title.Equals("Dossiers", StringComparison.OrdinalIgnoreCase));
        if (folders is null)
        {
            folders = new FenceDefinition
            {
                Title = "Dossiers",
                Bounds = new RectD { X = 40, Y = 400, Width = 420, Height = 320 },
                ThemeId = settings.ActiveThemeId
            }.EnsureDefaults();
            settings.Fences.Add(folders);
        }
        else
        {
            folders.EnsureDefaults();
        }

        var docs = settings.Fences.FirstOrDefault(f =>
            f.Title.Equals("Documents", StringComparison.OrdinalIgnoreCase));

        // Force folder rule to the Dossiers fence (overwrite stale target ids).
        UpsertRule(settings, "Dossiers", "<folder>", folders.Id, folders.ActiveTabId, priority: 1);
        UpsertRule(
            settings,
            "Catch-all",
            "*.*",
            docs?.Id ?? folders.Id,
            docs?.ActiveTabId ?? folders.ActiveTabId,
            priority: 900);

        return settings;
    }

    private static void UpsertRule(
        AppSettings settings,
        string name,
        string pattern,
        string fenceId,
        string? tabId,
        int priority)
    {
        var existing = settings.Rules.FirstOrDefault(r =>
            r.Name.Equals(name, StringComparison.OrdinalIgnoreCase)
            || r.Pattern.Equals(pattern, StringComparison.OrdinalIgnoreCase));

        if (existing is null)
        {
            settings.Rules.Add(new OrganizeRule
            {
                Name = name,
                Pattern = pattern,
                TargetFenceId = fenceId,
                TargetTabId = tabId,
                Priority = priority,
                Enabled = true
            });
            return;
        }

        existing.Name = name;
        existing.Pattern = pattern;
        existing.TargetFenceId = fenceId;
        existing.TargetTabId = tabId;
        existing.Priority = priority;
        existing.Enabled = true;
    }
}
