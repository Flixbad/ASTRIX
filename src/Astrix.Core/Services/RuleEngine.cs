using Astrix.Core.Models;

namespace Astrix.Core.Services;

public sealed class RuleEngine
{
    public OrganizeRule? FindMatchingRule(AppSettings settings, string path)
    {
        var isDir = IsDirectory(path);
        return settings.Rules
            .Where(r => r.Enabled && !string.IsNullOrWhiteSpace(r.Pattern))
            .OrderBy(r => r.Priority)
            .FirstOrDefault(r => PatternMatcher.Matches(path, r.Pattern, isDir));
    }

    public int ApplyRules(AppSettings settings, IEnumerable<string> desktopItemPaths)
    {
        var moved = 0;
        ClearAutoAssignments(settings);

        var paths = desktopItemPaths
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var foldersFence = FindFoldersFence(settings);

        // Pass 1 — real directories always go to Dossiers (before any file rules).
        if (foldersFence is not null)
        {
            foldersFence.EnsureDefaults();
            var tab = foldersFence.GetActiveTab() ?? foldersFence.Tabs[0];
            foreach (var path in paths.Where(IsDirectory))
            {
                if (tab.ItemPaths.Contains(path, StringComparer.OrdinalIgnoreCase)) continue;
                tab.ItemPaths.Add(path);
                moved++;
            }
        }

        // Pass 2 — files via rules (folders already assigned are skipped).
        foreach (var path in paths.Where(p => !IsDirectory(p)))
        {
            if (TryAssignPath(settings, path, skipIfAlreadyAssigned: true))
            {
                moved++;
            }
        }

        // Pass 3 — any leftover (edge cases) into catch-all / dossiers.
        foreach (var path in paths)
        {
            if (IsAlreadyAssigned(settings, path)) continue;
            if (TryAssignPath(settings, path, skipIfAlreadyAssigned: true))
            {
                moved++;
            }
            else if (foldersFence is not null)
            {
                foldersFence.EnsureDefaults();
                var tab = foldersFence.GetActiveTab() ?? foldersFence.Tabs[0];
                if (!tab.ItemPaths.Contains(path, StringComparer.OrdinalIgnoreCase))
                {
                    tab.ItemPaths.Add(path);
                    moved++;
                }
            }
        }

        return moved;
    }

    public bool AssignNewItem(AppSettings settings, string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return false;
        if (!File.Exists(path) && !Directory.Exists(path)) return false;
        if (IsAlreadyAssigned(settings, path)) return false;

        if (IsDirectory(path))
        {
            var foldersFence = FindFoldersFence(settings);
            if (foldersFence is not null)
            {
                foldersFence.EnsureDefaults();
                var tab = foldersFence.GetActiveTab() ?? foldersFence.Tabs[0];
                if (!tab.ItemPaths.Contains(path, StringComparer.OrdinalIgnoreCase))
                {
                    tab.ItemPaths.Add(path);
                    return true;
                }
            }
        }

        return TryAssignPath(settings, path, skipIfAlreadyAssigned: true);
    }

    public bool IsAlreadyAssigned(AppSettings settings, string path) =>
        settings.Fences.Any(f =>
            string.IsNullOrWhiteSpace(f.PortalPath) &&
            f.Tabs.Any(t => t.ItemPaths.Contains(path, StringComparer.OrdinalIgnoreCase)));

    private bool TryAssignPath(AppSettings settings, string path, bool skipIfAlreadyAssigned)
    {
        if (skipIfAlreadyAssigned && IsAlreadyAssigned(settings, path))
        {
            return false;
        }

        var rule = FindMatchingRule(settings, path);
        if (rule?.TargetFenceId is null)
        {
            return false;
        }

        var fence = settings.Fences.FirstOrDefault(f => f.Id == rule.TargetFenceId);
        if (fence is null)
        {
            return false;
        }

        fence.EnsureDefaults();
        var tab = fence.Tabs.FirstOrDefault(t => t.Id == rule.TargetTabId) ?? fence.Tabs[0];
        if (tab.ItemPaths.Contains(path, StringComparer.OrdinalIgnoreCase))
        {
            return false;
        }

        tab.ItemPaths.Add(path);
        return true;
    }

    private static FenceDefinition? FindFoldersFence(AppSettings settings) =>
        settings.Fences.FirstOrDefault(f => f.Title.Equals("Dossiers", StringComparison.OrdinalIgnoreCase))
        ?? settings.Fences.FirstOrDefault(f =>
            settings.Rules.Any(r =>
                r.TargetFenceId == f.Id &&
                (r.Pattern.Contains("<folder>", StringComparison.OrdinalIgnoreCase)
                 || r.Pattern.Contains("<dir>", StringComparison.OrdinalIgnoreCase)
                 || r.Pattern.Contains("<dossier>", StringComparison.OrdinalIgnoreCase))));

    private static bool IsDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path)) return true;
            if (File.Exists(path)) return false;
            var attrs = File.GetAttributes(path);
            return attrs.HasFlag(FileAttributes.Directory);
        }
        catch
        {
            return Directory.Exists(path);
        }
    }

    private static void ClearAutoAssignments(AppSettings settings)
    {
        foreach (var fence in settings.Fences)
        {
            foreach (var tab in fence.Tabs)
            {
                if (string.IsNullOrWhiteSpace(fence.PortalPath))
                {
                    tab.ItemPaths.Clear();
                }
            }
        }
    }
}
