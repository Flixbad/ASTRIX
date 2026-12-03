namespace Astrix.Core.Models;

public sealed class TabDefinition
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "Général";
    public List<string> ItemPaths { get; set; } = [];
    public List<string> FilterPatterns { get; set; } = [];

    public TabDefinition Clone() => new()
    {
        Id = Id,
        Name = Name,
        ItemPaths = [.. ItemPaths],
        FilterPatterns = [.. FilterPatterns]
    };
}
