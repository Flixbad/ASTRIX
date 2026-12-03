namespace Astrix.Core.Models;

public sealed class DesktopProfile
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "Profil";
    public string Kind { get; set; } = "custom"; // work | games | stream | custom
    public List<FenceDefinition> Fences { get; set; } = [];
    public List<OrganizeRule> Rules { get; set; } = [];
    public GlobalFenceDefaults GlobalDefaults { get; set; } = new();
    public string ActiveThemeId { get; set; } = ThemeDefinition.NeonBlueId;

    public DesktopProfile Clone() => new()
    {
        Id = Id,
        Name = Name,
        Kind = Kind,
        Fences = Fences.Select(f => f.Clone()).ToList(),
        Rules = Rules.Select(r => r.Clone()).ToList(),
        GlobalDefaults = GlobalDefaults.Clone(),
        ActiveThemeId = ActiveThemeId
    };

    public static DesktopProfile FromSettings(string name, string kind, AppSettings settings) => new()
    {
        Name = name,
        Kind = kind,
        Fences = settings.Fences.Select(f => f.Clone()).ToList(),
        Rules = settings.Rules.Select(r => r.Clone()).ToList(),
        GlobalDefaults = (settings.GlobalDefaults ?? new GlobalFenceDefaults()).Clone(),
        ActiveThemeId = settings.ActiveThemeId
    };
}
