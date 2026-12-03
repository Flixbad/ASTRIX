using System.IO;
using System.Windows;
using System.Windows.Threading;
using Astrix.Core.Models;
using Astrix.Core.Services;
using Astrix.Shell.Desktop;
using Astrix.Shell.Shell;

namespace Astrix.UI.Fences;

public sealed class FenceManager : IDisposable
{
    private readonly SettingsStore _store;
    private readonly RuleEngine _ruleEngine = new();
    private readonly List<FenceWindow> _windows = [];
    private readonly DesktopWatcher _desktopWatcher = new();
    private readonly Dispatcher _dispatcher;
    private RecycleBinAnchor? _recycleBin;
    private AppSettings _settings;

    public FenceManager(SettingsStore store, AppSettings settings)
    {
        _store = store;
        _settings = settings;
        _dispatcher = Dispatcher.CurrentDispatcher;
        _desktopWatcher.ItemsChanged += OnDesktopItemsChanged;
    }

    public AppSettings Settings => _settings;

    public void Start()
    {
        SettingsMigrator.EnsureLatest(_settings);
        ClampAll();
        RebuildWindows();
        ApplyDesktopIconPolicy();
        SetVisible(_settings.FencesVisible);
        // First pass: organize whatever is already on the desktop.
        AutoOrganizeDesktop(silent: true);
        StartDesktopWatch();
    }

    public void ReloadFrom(AppSettings settings)
    {
        _settings = settings;
        SettingsMigrator.EnsureLatest(_settings);
        ClampAll();
        RebuildWindows();
        ApplyDesktopIconPolicy();
        SetVisible(_settings.FencesVisible);
        StartDesktopWatch();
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
        _settings.GlobalDefaults ??= new GlobalFenceDefaults();
        _settings.GlobalDefaults.ApplyTo(fence);

        _settings.Fences.Add(fence);
        var window = CreateWindow(fence);
        Save();
        return window;
    }

    public void AutoOrganizeDesktop(bool silent = false)
    {
        SettingsMigrator.EnsureLatest(_settings);

        // Ensure Dossiers fence window exists if migration just added it.
        foreach (var fence in _settings.Fences)
        {
            if (_windows.All(w => w.Definition.Id != fence.Id))
            {
                CreateWindow(fence);
            }
        }

        var paths = DesktopFolderService.ListDesktopPaths();
        var count = _ruleEngine.ApplyRules(_settings, paths);
        RefreshFenceContents();

        // Après rangement : le bureau Windows doit être vide (icônes natives masquées).
        _settings.HideDesktopIcons = true;
        ApplyDesktopIconPolicy();
        EnsureRecycleBinAnchor();

        Save();
        if (!silent)
        {
            MessageBox.Show(
                $"{count} élément(s) rangés dans les cases ASTRIX (y compris les dossiers).\nLes icônes du Bureau sont masquées — seule la Corbeille reste accessible.",
                "ASTRIX",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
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
        DesktopIconService.SetDesktopIconsHidden(_settings.HideDesktopIcons);
        if (_settings.HideDesktopIcons)
        {
            EnsureRecycleBinAnchor();
        }
        else
        {
            CloseRecycleBinAnchor();
        }
    }

    public void Shutdown()
    {
        _desktopWatcher.Stop();
        CloseRecycleBinAnchor();
        DesktopIconService.RestoreDesktopIcons();
        foreach (var window in _windows.ToList())
        {
            window.Close();
        }

        _windows.Clear();
        Save();
    }

    public void Dispose()
    {
        CloseRecycleBinAnchor();
        _desktopWatcher.Dispose();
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

        if (_recycleBin is not null)
        {
            DesktopWindowService.RePinToDesktop(_recycleBin);
        }

        DesktopIconService.ReapplyIfNeeded();
    }

    private void EnsureRecycleBinAnchor()
    {
        if (_recycleBin is not null) return;
        _recycleBin = new RecycleBinAnchor();
        _recycleBin.Show();
    }

    private void CloseRecycleBinAnchor()
    {
        if (_recycleBin is null) return;
        _recycleBin.Close();
        _recycleBin = null;
    }

    private void StartDesktopWatch()
    {
        _desktopWatcher.Stop();
        if (_settings.AutoOrganizeLive)
        {
            _desktopWatcher.Start();
        }
    }

    private void OnDesktopItemsChanged(IReadOnlyList<string> paths)
    {
        _dispatcher.BeginInvoke(() =>
        {
            if (!_settings.AutoOrganizeLive) return;

            var changed = false;
            foreach (var path in paths)
            {
                // Deleted / renamed away: drop from fences.
                if (!File.Exists(path) && !Directory.Exists(path))
                {
                    changed |= RemovePathFromFences(path);
                    continue;
                }

                // Path may be a rename target — drop any previous temp name already in a fence.
                // (e.g. "Nouveau dossier" → "Projets")
                changed |= RemoveMissingAssignments();

                WaitForPathReady(path);
                if (_ruleEngine.AssignNewItem(_settings, path))
                {
                    changed = true;
                }
            }

            if (changed)
            {
                RefreshFenceContents();
                if (_settings.HideDesktopIcons)
                {
                    DesktopIconService.ReapplyIfNeeded();
                }

                Save();
            }
            else
            {
                // Still refresh so renamed labels update if already assigned.
                RefreshFenceContents();
            }
        });
    }

    private bool RemoveMissingAssignments()
    {
        var removed = false;
        foreach (var fence in _settings.Fences)
        {
            if (!string.IsNullOrWhiteSpace(fence.PortalPath)) continue;
            foreach (var tab in fence.Tabs)
            {
                removed |= tab.ItemPaths.RemoveAll(p => !File.Exists(p) && !Directory.Exists(p)) > 0;
            }
        }

        return removed;
    }

    private bool RemovePathFromFences(string path)
    {
        var removed = false;
        foreach (var fence in _settings.Fences)
        {
            if (!string.IsNullOrWhiteSpace(fence.PortalPath)) continue;
            foreach (var tab in fence.Tabs)
            {
                removed |= tab.ItemPaths.RemoveAll(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase)) > 0;
            }
        }

        return removed;
    }

    private static void WaitForPathReady(string path)
    {
        for (var i = 0; i < 10; i++)
        {
            try
            {
                if (Directory.Exists(path)) return;
                if (File.Exists(path))
                {
                    using var stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                    return;
                }
            }
            catch
            {
                // still locked / being created
            }

            Thread.Sleep(80);
        }
    }

    private void RefreshFenceContents()
    {
        foreach (var window in _windows)
        {
            var def = _settings.Fences.FirstOrDefault(f => f.Id == window.Definition.Id);
            if (def is null) continue;
            window.ApplyDefinition(def, ResolveTheme(def));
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
