using Astrix.Core.Models;

namespace Astrix.Core.Services;

public sealed class RuleEngine
{
    public OrganizeRule? FindMatchingRule(AppSettings settings, string path)
    {
        var isDir = Directory.Exists(path);
        return settings.Rules
            .Where(r => r.Enabled && !string.IsNullOrWhiteSpace(r.Pattern))
            .OrderBy(r => r.Priority)
            .FirstOrDefault(r => PatternMatcher.Matches(path, r.Pattern, isDir));
    }

    public int ApplyRules(AppSettings settings, IEnumerable<string> desktopItemPaths)
    {
        var moved = 0;
        ClearAutoAssignments(settings);

        foreach (var path in desktopItemPaths.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (TryAssignPath(settings, path, skipIfAlreadyAssigned: false))
            {
                moved++;
            }
        }

        return moved;
    }

    /// <summary>
    /// Assigns a single new desktop item without wiping existing fence contents.
    /// </summary>
    public bool AssignNewItem(AppSettings settings, string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return false;
        if (!File.Exists(path) && !Directory.Exists(path)) return false;
        if (IsAlreadyAssigned(settings, path)) return false;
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
