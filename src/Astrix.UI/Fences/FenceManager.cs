using System.Windows;
using Astrix.Core.Models;
using Astrix.Core.Services;
using Astrix.Shell.Desktop;
using Astrix.Shell.Shell;

namespace Astrix.UI.Fences;

public sealed class FenceManager
{
    private readonly SettingsStore _store;
    private readonly RuleEngine _ruleEngine = new();
    private readonly List<FenceWindow> _windows = [];
    private AppSettings _settings;

    public FenceManager(SettingsStore store, AppSettings settings)
    {
        _store = store;
        _settings = settings;
    }

    public AppSettings Settings => _settings;

    public void Start()
    {
        ClampAll();
        RebuildWindows();
        ApplyDesktopIconPolicy();
        SetVisible(_settings.FencesVisible);
    }

    public void ReloadFrom(AppSettings settings)
    {
        _settings = settings;
        ClampAll();
        RebuildWindows();
        ApplyDesktopIconPolicy();
        SetVisible(_settings.FencesVisible);
    }

    public void RebuildWindows()
    {
        foreach (var window in _windows.ToList())
        {
            window.Close();
        }

        _windows.Clear();
        foreach (var fence in _settings.Fences)
        {
            CreateWindow(fence);
        }
    }

    public FenceWindow CreateFence(string? title = null)
    {
        var monitors = MonitorService.GetMonitors();
        var primary = monitors.FirstOrDefault(m => m.IsPrimary) ?? monitors[0];
        var fence = new FenceDefinition
        {
            Title = title ?? $"Case {_settings.Fences.Count + 1}",
            Bounds = new RectD
            {
                X = primary.X + 80 + (_settings.Fences.Count % 4) * 40,
                Y = primary.Y + 80 + (_settings.Fences.Count % 4) * 40,
                Width = 340,
                Height = 280
            },
            MonitorId = primary.Id,
            ThemeId = _settings.ActiveThemeId
        }.EnsureDefaults();

        _settings.Fences.Add(fence);
        var window = CreateWindow(fence);
        Save();
        return window;
    }

    public void AutoOrganizeDesktop()
    {
        var paths = DesktopFolderService.ListDesktopPaths();
        var count = _ruleEngine.ApplyRules(_settings, paths);
        foreach (var window in _windows)
        {
            var def = _settings.Fences.First(f => f.Id == window.Definition.Id);
            window.ApplyDefinition(def, ResolveTheme(def));
        }

        Save();
        MessageBox.Show($"{count} élément(s) organisés dans les cases.", "ASTRIX", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    public void SetVisible(bool visible)
    {
        _settings.FencesVisible = visible;
        foreach (var window in _windows)
        {
            window.Visibility = visible ? Visibility.Visible : Visibility.Hidden;
        }

        Save();
    }

    public void ToggleVisible() => SetVisible(!_settings.FencesVisible);

    public void ApplyDesktopIconPolicy()
    {
        if (_settings.HideDesktopIcons)
        {
            DesktopIconService.SetDesktopIconsHidden(true);
        }
        else
        {
            DesktopIconService.SetDesktopIconsHidden(false);
        }
    }

    public void Shutdown()
    {
        DesktopIconService.RestoreDesktopIcons();
        foreach (var window in _windows.ToList())
        {
            window.Close();
        }

        _windows.Clear();
        Save();
    }

    public void EditFence(FenceWindow window)
    {
        var themes = ThemeDefinition.BuiltIn.Concat(_settings.CustomThemes).ToList();
        var editor = new FenceEditWindow(window.Definition, themes)
        {
            Owner = Application.Current?.MainWindow
        };
        if (editor.ShowDialog() == true)
        {
            window.ApplyDefinition(window.Definition, ResolveTheme(window.Definition));
            Save();
        }
    }

    public void DeleteFence(FenceWindow window)
    {
        _settings.Fences.RemoveAll(f => f.Id == window.Definition.Id);
        _windows.Remove(window);
        window.Close();
        Save();
    }

    public void RePinAll()
    {
        foreach (var window in _windows)
        {
            DesktopWindowService.RePinToDesktop(window);
        }
    }

    private FenceWindow CreateWindow(FenceDefinition fence)
    {
        var window = new FenceWindow(fence);
        window.ApplyDefinition(fence, ResolveTheme(fence));
        window.Changed += OnFenceChanged;
        window.RequestEdit += EditFence;
        window.RequestDelete += DeleteFence;
        window.Show();
        _windows.Add(window);
        return window;
    }

    private void OnFenceChanged(FenceWindow window)
    {
        var index = _settings.Fences.FindIndex(f => f.Id == window.Definition.Id);
        if (index >= 0)
        {
            _settings.Fences[index] = window.Definition;
        }

        Save();
    }

    private ThemeDefinition ResolveTheme(FenceDefinition fence) =>
        _settings.ResolveTheme(string.IsNullOrWhiteSpace(fence.ThemeId) ? _settings.ActiveThemeId : fence.ThemeId);

    private void ClampAll()
    {
        var monitors = MonitorService.GetMonitors();
        foreach (var fence in _settings.Fences)
        {
            MonitorLayout.ClampFenceToMonitors(fence, monitors);
        }
    }

    private void Save() => _store.Save(_settings);
}
