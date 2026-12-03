using Astrix.Core.Models;

namespace Astrix.Core.Services;

public sealed class RuleEngine
{
    public OrganizeRule? FindMatchingRule(AppSettings settings, string path)
    {
        var fileName = Path.GetFileName(path);
        return settings.Rules
            .Where(r => r.Enabled && !string.IsNullOrWhiteSpace(r.Pattern))
            .OrderBy(r => r.Priority)
            .FirstOrDefault(r => PatternMatcher.Matches(fileName, r.Pattern));
    }

    public int ApplyRules(AppSettings settings, IEnumerable<string> desktopItemPaths)
    {
        var moved = 0;
        ClearAutoAssignments(settings);

        foreach (var path in desktopItemPaths.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var rule = FindMatchingRule(settings, path);
            if (rule?.TargetFenceId is null)
            {
                continue;
            }

            var fence = settings.Fences.FirstOrDefault(f => f.Id == rule.TargetFenceId);
            if (fence is null)
            {
                continue;
            }

            fence.EnsureDefaults();
            var tab = fence.Tabs.FirstOrDefault(t => t.Id == rule.TargetTabId) ?? fence.Tabs[0];
            if (!tab.ItemPaths.Contains(path, StringComparer.OrdinalIgnoreCase))
            {
                tab.ItemPaths.Add(path);
                moved++;
            }
        }

        return moved;
    }

    private static void ClearAutoAssignments(AppSettings settings)
    {
        foreach (var fence in settings.Fences)
        {
            foreach (var tab in fence.Tabs)
            {
                // Keep portal fences intact; only clear explicit item lists for desktop organization.
                if (string.IsNullOrWhiteSpace(fence.PortalPath))
                {
                    tab.ItemPaths.Clear();
                }
            }
        }
    }
}
