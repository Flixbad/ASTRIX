namespace Astrix.Core.Models;

public sealed class HotkeySettings
{
    public string NewFence { get; set; } = "Ctrl+Alt+N";
    public string ToggleVisibility { get; set; } = "Ctrl+Alt+H";
    public string AutoOrganize { get; set; } = "Ctrl+Alt+T";
    public string OpenSettings { get; set; } = "Ctrl+Alt+S";
    public string Search { get; set; } = "Ctrl+F";
    public string Tidy { get; set; } = "Ctrl+Alt+Y";

    public HotkeySettings Clone() => new()
    {
        NewFence = NewFence,
        ToggleVisibility = ToggleVisibility,
        AutoOrganize = AutoOrganize,
        OpenSettings = OpenSettings,
        Search = Search,
        Tidy = Tidy
    };
}
