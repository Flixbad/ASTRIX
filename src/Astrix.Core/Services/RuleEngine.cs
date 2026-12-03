using Astrix.Core.Models;

namespace Astrix.Core.Services;

public sealed class RuleEngine
{
    public OrganizeRule? FindMatchingRule(AppSettings settings, string path)
    {
        return settings.Rules
            .Where(r => r.Enabled)
            .OrderBy(r => r.Priority)
            .FirstOrDefault(r => MatchesRule(r, path));
    }

    public bool MatchesRule(OrganizeRule rule, string path)
    {
        try
        {
            var isDir = Directory.Exists(path);
            var name = Path.GetFileName(path);

            return rule.MatchMode switch
            {
                RuleMatchMode.NameContains =>
                    !string.IsNullOrWhiteSpace(rule.Pattern) &&
                    name.Contains(rule.Pattern, StringComparison.OrdinalIgnoreCase),

                RuleMatchMode.NewerThanDays =>
                    GetTimestamp(path) >= DateTime.UtcNow.AddDays(-Math.Max(1, rule.MatchValue)),

                RuleMatchMode.OlderThanDays =>
                    GetTimestamp(path) < DateTime.UtcNow.AddDays(-Math.Max(1, rule.MatchValue)),

                RuleMatchMode.LargerThanMb =>
                    !isDir && GetSizeBytes(path) >= rule.MatchValue * 1024d * 1024d,

                RuleMatchMode.SmallerThanMb =>
                    !isDir && GetSizeBytes(path) <= rule.MatchValue * 1024d * 1024d,

                RuleMatchMode.Recent =>
                    GetTimestamp(path) >= DateTime.UtcNow.AddDays(-Math.Max(1, rule.MatchValue <= 0 ? 7 : rule.MatchValue)),

                _ => PatternMatcher.Matches(path, string.IsNullOrWhiteSpace(rule.Pattern) ? "*.*" : rule.Pattern, isDir)
            };
        }
        catch
        {
            return false;
        }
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

        if (foldersFence is not null)
        {
            foldersFence.EnsureDefaults();
            var tab = foldersFence.GetActiveTab() ?? foldersFence.Tabs[0];
            foreach (var path in paths.Where(Directory.Exists))
            {
                if (tab.ItemPaths.Contains(path, StringComparer.OrdinalIgnoreCase)) continue;
                tab.ItemPaths.Add(path);
                moved++;
            }
        }

        foreach (var path in paths.Where(p => !Directory.Exists(p)))
        {
            if (TryAssignPath(settings, path, skipIfAlreadyAssigned: true))
            {
                moved++;
            }
        }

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

    public TidyPlan BuildTidyPlan(AppSettings settings, IEnumerable<string> desktopItemPaths)
    {
        var plan = new TidyPlan();
        foreach (var path in desktopItemPaths.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (IsAlreadyAssigned(settings, path) && !Directory.Exists(path))
            {
                // Still allow reassignment preview via matching rule
            }

            var rule = FindMatchingRule(settings, path);
            if (rule?.TargetFenceId is null) continue;
            var fence = settings.Fences.FirstOrDefault(f => f.Id == rule.TargetFenceId);
            if (fence is null) continue;

            plan.Moves.Add(new TidyMove
            {
                SourcePath = path,
                TargetFenceId = fence.Id,
                TargetFenceTitle = fence.Title,
                RuleName = rule.Name
            });
        }

        return plan;
    }

    public List<TidyUndoEntry> ApplyTidyPlan(AppSettings settings, TidyPlan plan)
    {
        var undo = new List<TidyUndoEntry>();
        foreach (var move in plan.Moves)
        {
            string? prevFence = null;
            string? prevTab = null;
            foreach (var fence in settings.Fences)
            {
                foreach (var tab in fence.Tabs)
                {
                    if (tab.ItemPaths.RemoveAll(p => string.Equals(p, move.SourcePath, StringComparison.OrdinalIgnoreCase)) > 0)
                    {
                        prevFence = fence.Id;
                        prevTab = tab.Id;
                    }
                }
            }

            var target = settings.Fences.FirstOrDefault(f => f.Id == move.TargetFenceId);
            if (target is null) continue;
            target.EnsureDefaults();
            var targetTab = target.GetActiveTab() ?? target.Tabs[0];
            if (!targetTab.ItemPaths.Contains(move.SourcePath, StringComparer.OrdinalIgnoreCase))
            {
                targetTab.ItemPaths.Add(move.SourcePath);
            }

            undo.Add(new TidyUndoEntry
            {
                Path = move.SourcePath,
                PreviousFenceId = prevFence,
                PreviousTabId = prevTab
            });
        }

        return undo;
    }

    public void UndoTidy(AppSettings settings, IEnumerable<TidyUndoEntry> undo)
    {
        foreach (var entry in undo)
        {
            foreach (var fence in settings.Fences)
            {
                foreach (var tab in fence.Tabs)
                {
                    tab.ItemPaths.RemoveAll(p => string.Equals(p, entry.Path, StringComparison.OrdinalIgnoreCase));
                }
            }

            if (entry.PreviousFenceId is null) continue;
            var fenceBack = settings.Fences.FirstOrDefault(f => f.Id == entry.PreviousFenceId);
            if (fenceBack is null) continue;
            fenceBack.EnsureDefaults();
            var tabBack = fenceBack.Tabs.FirstOrDefault(t => t.Id == entry.PreviousTabId) ?? fenceBack.Tabs[0];
            if (!tabBack.ItemPaths.Contains(entry.Path, StringComparer.OrdinalIgnoreCase))
            {
                tabBack.ItemPaths.Add(entry.Path);
            }
        }
    }

    public bool AssignNewItem(AppSettings settings, string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return false;
        if (!File.Exists(path) && !Directory.Exists(path)) return false;
        if (IsAlreadyAssigned(settings, path)) return false;

        if (Directory.Exists(path))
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

    public bool MoveItem(AppSettings settings, string path, string targetFenceId, string? targetTabId = null)
    {
        foreach (var fence in settings.Fences)
        {
            foreach (var tab in fence.Tabs)
            {
                tab.ItemPaths.RemoveAll(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase));
            }
        }

        var target = settings.Fences.FirstOrDefault(f => f.Id == targetFenceId);
        if (target is null) return false;
        if (!string.IsNullOrWhiteSpace(target.PortalPath)) return false;
        target.EnsureDefaults();
        var tabTarget = target.Tabs.FirstOrDefault(t => t.Id == targetTabId) ?? target.GetActiveTab() ?? target.Tabs[0];
        if (!tabTarget.ItemPaths.Contains(path, StringComparer.OrdinalIgnoreCase))
        {
            tabTarget.ItemPaths.Add(path);
        }

        return true;
    }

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

    private static DateTime GetTimestamp(string path)
    {
        try
        {
            if (Directory.Exists(path)) return Directory.GetLastWriteTimeUtc(path);
            if (File.Exists(path)) return File.GetLastWriteTimeUtc(path);
        }
        catch { /* ignore */ }
        return DateTime.MinValue;
    }

    private static long GetSizeBytes(string path)
    {
        try
        {
            if (File.Exists(path)) return new FileInfo(path).Length;
        }
        catch { /* ignore */ }
        return 0;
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
