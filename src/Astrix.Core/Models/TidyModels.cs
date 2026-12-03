namespace Astrix.Core.Models;

public sealed class TidyMove
{
    public string SourcePath { get; set; } = string.Empty;
    public string TargetFenceId { get; set; } = string.Empty;
    public string TargetFenceTitle { get; set; } = string.Empty;
    public string RuleName { get; set; } = string.Empty;
}

public sealed class TidyPlan
{
    public List<TidyMove> Moves { get; set; } = [];
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
}

public sealed class TidyUndoEntry
{
    public string Path { get; set; } = string.Empty;
    public string? PreviousFenceId { get; set; }
    public string? PreviousTabId { get; set; }
}
