namespace Astrix.Core.Models;

public sealed class ThemeDefinition
{
    public const string NeonBlueId = "neon-blue";
    public const string IceWhiteId = "ice-white";
    public const string ObsidianId = "obsidian";

    public string Id { get; set; } = NeonBlueId;
    public string Name { get; set; } = "Neon Blue";
    public string Background { get; set; } = "#E60A0A0C";
    public string Accent { get; set; } = "#00AEEF";
    public string Text { get; set; } = "#F5F7FA";
    public string Metal { get; set; } = "#C8D0DC";
    public string Border { get; set; } = "#6600AEEF";
    public string TitleBar { get; set; } = "#CC12151A";

    public static IReadOnlyList<ThemeDefinition> BuiltIn { get; } =
    [
        new ThemeDefinition
        {
            Id = NeonBlueId,
            Name = "Neon Blue",
            Background = "#E60A0A0C",
            Accent = "#00AEEF",
            Text = "#F5F7FA",
            Metal = "#C8D0DC",
            Border = "#9900AEEF",
            TitleBar = "#CC10151C"
        },
        new ThemeDefinition
        {
            Id = IceWhiteId,
            Name = "Ice White",
            Background = "#E6F4F8FC",
            Accent = "#0088CC",
            Text = "#0E141B",
            Metal = "#5A6775",
            Border = "#9900AEEF",
            TitleBar = "#CCFFFFFF"
        },
        new ThemeDefinition
        {
            Id = ObsidianId,
            Name = "Obsidian",
            Background = "#F2050508",
            Accent = "#4FC3F7",
            Text = "#EEF3F8",
            Metal = "#9AA4B2",
            Border = "#664FC3F7",
            TitleBar = "#CC090B10"
        }
    ];

    public static ThemeDefinition GetOrDefault(string? id)
    {
        return BuiltIn.FirstOrDefault(t => t.Id == id) ?? BuiltIn[0];
    }

    public ThemeDefinition Clone() => new()
    {
        Id = Id,
        Name = Name,
        Background = Background,
        Accent = Accent,
        Text = Text,
        Metal = Metal,
        Border = Border,
        TitleBar = TitleBar
    };
}
