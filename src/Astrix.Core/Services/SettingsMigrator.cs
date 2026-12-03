using Astrix.Core.Models;

namespace Astrix.Core.Services;

public static class SettingsMigrator
{
    public static AppSettings EnsureLatest(AppSettings settings)
    {
        settings.Version = Math.Max(settings.Version, 2);

        // Dedicated folders fence
        var folders = settings.Fences.FirstOrDefault(f =>
            f.Title.Equals("Dossiers", StringComparison.OrdinalIgnoreCase));
        if (folders is null)
        {
            folders = new FenceDefinition
            {
                Title = "Dossiers",
                Bounds = new RectD { X = 40, Y = 400, Width = 360, Height = 280 },
                ThemeId = settings.ActiveThemeId
            }.EnsureDefaults();
            settings.Fences.Add(folders);
        }
        else
        {
            folders.EnsureDefaults();
        }

        EnsureRule(settings, "Dossiers", "<folder>", folders.Id, folders.ActiveTabId, priority: 5);
        EnsureRule(settings, "Catch-all", "*.*", 
            settings.Fences.FirstOrDefault(f => f.Title.Equals("Documents", StringComparison.OrdinalIgnoreCase))?.Id
            ?? folders.Id,
            settings.Fences.FirstOrDefault(f => f.Title.Equals("Documents", StringComparison.OrdinalIgnoreCase))?.ActiveTabId
            ?? folders.ActiveTabId,
            priority: 900);

        // Make sure folder rule exists even if user renamed fences but kept apps/docs/media
        if (!settings.Rules.Any(r => PatternMatcher.IsFolderToken(r.Pattern.Split(';')[0].Trim()) ||
                                     r.Pattern.Contains("<folder>", StringComparison.OrdinalIgnoreCase) ||
                                     r.Pattern.Contains("<dir>", StringComparison.OrdinalIgnoreCase) ||
                                     r.Pattern.Contains("<dossier>", StringComparison.OrdinalIgnoreCase)))
        {
            settings.Rules.Insert(0, new OrganizeRule
            {
                Name = "Dossiers",
                Pattern = "<folder>",
                TargetFenceId = folders.Id,
                TargetTabId = folders.ActiveTabId,
                Priority = 5,
                Enabled = true
            });
        }

        return settings;
    }

    private static void EnsureRule(
        AppSettings settings,
        string name,
        string pattern,
        string? fenceId,
        string? tabId,
        int priority)
    {
        if (fenceId is null) return;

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

        existing.Pattern = pattern;
        existing.TargetFenceId ??= fenceId;
        existing.TargetTabId ??= tabId;
        existing.Enabled = true;
        if (existing.Priority == 0) existing.Priority = priority;
    }
}
