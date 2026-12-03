namespace Astrix.Core.Models;

public sealed class FenceDefinition
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Title { get; set; } = "Nouvelle case";
    public RectD Bounds { get; set; } = new();
    public string? MonitorId { get; set; }
    public double Opacity { get; set; } = 0.92;
    public string ThemeId { get; set; } = ThemeDefinition.NeonBlueId;
    public bool IsLocked { get; set; }
    public bool IsRolledUp { get; set; }
    public bool GhostMode { get; set; }
    public bool UseBlur { get; set; } = true;
    public double GlowStrength { get; set; } = 0.65;
    public int IconSize { get; set; } = 48;
    public string? PortalPath { get; set; }
    public string? BackgroundImagePath { get; set; }
    public bool MatchWallpaper { get; set; }
    public string ActiveTabId { get; set; } = string.Empty;
    public List<TabDefinition> Tabs { get; set; } = [];
    public string LocalSearchQuery { get; set; } = string.Empty;

    public FenceDefinition EnsureDefaults()
    {
        if (Tabs.Count == 0)
        {
            var tab = new TabDefinition { Name = "Général" };
            Tabs.Add(tab);
            ActiveTabId = tab.Id;
        }

        if (string.IsNullOrWhiteSpace(ActiveTabId) || Tabs.All(t => t.Id != ActiveTabId))
        {
            ActiveTabId = Tabs[0].Id;
        }

        Bounds.Width = Math.Max(180, Bounds.Width);
        Bounds.Height = Math.Max(120, Bounds.Height);
        Opacity = Math.Clamp(Opacity, 0.2, 1.0);
        IconSize = Math.Clamp(IconSize, 32, 96);
        GlowStrength = Math.Clamp(GlowStrength, 0, 1);
        return this;
    }

    public TabDefinition? GetActiveTab()
    {
        EnsureDefaults();
        return Tabs.FirstOrDefault(t => t.Id == ActiveTabId) ?? Tabs.FirstOrDefault();
    }

    public FenceDefinition Clone() => new()
    {
        Id = Id,
        Title = Title,
        Bounds = Bounds.Clone(),
        MonitorId = MonitorId,
        Opacity = Opacity,
        ThemeId = ThemeId,
        IsLocked = IsLocked,
        IsRolledUp = IsRolledUp,
        GhostMode = GhostMode,
        UseBlur = UseBlur,
        GlowStrength = GlowStrength,
        IconSize = IconSize,
        PortalPath = PortalPath,
        BackgroundImagePath = BackgroundImagePath,
        MatchWallpaper = MatchWallpaper,
        ActiveTabId = ActiveTabId,
        Tabs = Tabs.Select(t => t.Clone()).ToList(),
        LocalSearchQuery = LocalSearchQuery
    };
}
