namespace Astrix.Core.Models;

public sealed class OrganizeRule
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "Nouvelle règle";
    public string Pattern { get; set; } = "*.*";
    public string? TargetFenceId { get; set; }
    public string? TargetTabId { get; set; }
    public int Priority { get; set; }
    public bool Enabled { get; set; } = true;

    public OrganizeRule Clone() => new()
    {
        Id = Id,
        Name = Name,
        Pattern = Pattern,
        TargetFenceId = TargetFenceId,
        TargetTabId = TargetTabId,
        Priority = Priority,
        Enabled = Enabled
    };
}
