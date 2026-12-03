namespace Astrix.Core.Models;

public sealed class AppSettings
{
    public int Version { get; set; } = 1;
    public bool StartWithWindows { get; set; } = true;
    public bool HideDesktopIcons { get; set; } = true;
    public bool AutoOrganizeLive { get; set; } = true;
    public bool FencesVisible { get; set; } = true;
    public string ActiveThemeId { get; set; } = ThemeDefinition.NeonBlueId;
    public GlobalFenceDefaults GlobalDefaults { get; set; } = new();
    public HotkeySettings Hotkeys { get; set; } = new();
    public bool SnapToGrid { get; set; } = true;
    public int GridSize { get; set; } = 20;
    public bool EnableAnimations { get; set; } = true;
    public string? ActiveProfileId { get; set; }
    public List<DesktopProfile> Profiles { get; set; } = [];
    public List<FenceDefinition> Fences { get; set; } = [];
    public List<OrganizeRule> Rules { get; set; } = [];
    public List<ThemeDefinition> CustomThemes { get; set; } = [];
    public List<TidyUndoEntry> LastTidyUndo { get; set; } = [];
    public UpdateSettings Updates { get; set; } = new();

    public static AppSettings CreateDefault()
    {
        var apps = new FenceDefinition
        {
            Title = "Applications",
            Bounds = new RectD { X = 40, Y = 60, Width = 360, Height = 320 },
            ThemeId = ThemeDefinition.NeonBlueId
        }.EnsureDefaults();

        var docs = new FenceDefinition
        {
            Title = "Documents",
            Bounds = new RectD { X = 430, Y = 60, Width = 360, Height = 320 },
            ThemeId = ThemeDefinition.NeonBlueId
        }.EnsureDefaults();

        var media = new FenceDefinition
        {
            Title = "Médias",
            Bounds = new RectD { X = 820, Y = 60, Width = 360, Height = 320 },
            ThemeId = ThemeDefinition.NeonBlueId
        }.EnsureDefaults();

        var folders = new FenceDefinition
        {
            Title = "Dossiers",
            Bounds = new RectD { X = 40, Y = 400, Width = 360, Height = 280 },
            ThemeId = ThemeDefinition.NeonBlueId
        }.EnsureDefaults();

        return new AppSettings
        {
            AutoOrganizeLive = true,
            Fences = [apps, docs, media, folders],
            Rules =
            [
                new OrganizeRule
                {
                    Name = "Dossiers",
                    Pattern = "<folder>",
                    TargetFenceId = folders.Id,
                    TargetTabId = folders.ActiveTabId,
                    Priority = 5
                },
                new OrganizeRule
                {
                    Name = "Applications",
                    Pattern = "*.exe;*.lnk;*.url",
                    TargetFenceId = apps.Id,
                    TargetTabId = apps.ActiveTabId,
                    Priority = 10
                },
                new OrganizeRule
                {
                    Name = "Documents",
                    Pattern = "*.pdf;*.doc;*.docx;*.xls;*.xlsx;*.ppt;*.pptx;*.txt;*.md",
                    TargetFenceId = docs.Id,
                    TargetTabId = docs.ActiveTabId,
                    Priority = 20
                },
                new OrganizeRule
                {
                    Name = "Images & Vidéos",
                    Pattern = "*.png;*.jpg;*.jpeg;*.gif;*.webp;*.bmp;*.mp4;*.mkv;*.avi;*.mov",
                    TargetFenceId = media.Id,
                    TargetTabId = media.ActiveTabId,
                    Priority = 30
                },
                new OrganizeRule
                {
                    Name = "Archives",
                    Pattern = "*.zip;*.rar;*.7z;*.tar;*.gz",
                    TargetFenceId = docs.Id,
                    TargetTabId = docs.ActiveTabId,
                    Priority = 40
                },
                new OrganizeRule
                {
                    Name = "Catch-all",
                    Pattern = "*.*",
                    TargetFenceId = docs.Id,
                    TargetTabId = docs.ActiveTabId,
                    Priority = 900
                }
            ]
        };
    }

    public ThemeDefinition ResolveTheme(string? themeId = null)
    {
        var id = themeId ?? ActiveThemeId;
        var custom = CustomThemes.FirstOrDefault(t => t.Id == id);
        return custom ?? ThemeDefinition.GetOrDefault(id);
    }
}
