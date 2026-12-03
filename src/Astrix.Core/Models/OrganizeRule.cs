namespace Astrix.Core.Models;

public enum RuleMatchMode
{
    Pattern = 0,
    NameContains = 1,
    NewerThanDays = 2,
    OlderThanDays = 3,
    LargerThanMb = 4,
    SmallerThanMb = 5,
    Recent = 6
}

public sealed class OrganizeRule
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "Nouvelle règle";
    public string Pattern { get; set; } = "*.*";
    public RuleMatchMode MatchMode { get; set; } = RuleMatchMode.Pattern;
    public double MatchValue { get; set; }
    public string? TargetFenceId { get; set; }
    public string? TargetTabId { get; set; }
    public int Priority { get; set; }
    public bool Enabled { get; set; } = true;

    public OrganizeRule Clone() => new()
    {
        Id = Id,
        Name = Name,
        Pattern = Pattern,
        MatchMode = MatchMode,
        MatchValue = MatchValue,
        TargetFenceId = TargetFenceId,
        TargetTabId = TargetTabId,
        Priority = Priority,
        Enabled = Enabled
    };
}
