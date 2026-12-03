using System.Drawing;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using Astrix.Core.Models;
using Astrix.Core.Services;
using Astrix.Shell.Desktop;
using Astrix.Shell.Input;
using Astrix.UI.Fences;
using Astrix.UI.Settings;
using Application = System.Windows.Application;
using Forms = System.Windows.Forms;
using MessageBox = System.Windows.MessageBox;

namespace Astrix.App;

public partial class App : Application
{
    private SettingsStore? _store;
    private FenceManager? _manager;
    private Forms.NotifyIcon? _tray;
    private HotkeyService? _hotkeys;
    private HiddenHostWindow? _host;
    private SettingsWindow? _settingsWindow;
    private Mutex? _mutex;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _mutex = new Mutex(true, "ASTRIX_SingleInstance_Mutex", out var created);
        if (!created)
        {
            MessageBox.Show("ASTRIX est déjà en cours d’exécution.", "ASTRIX", MessageBoxButton.OK, MessageBoxImage.Information);
            Shutdown();
            return;
        }

        DispatcherUnhandledException += (_, args) =>
        {
            MessageBox.Show(args.Exception.Message, "ASTRIX — Erreur", MessageBoxButton.OK, MessageBoxImage.Error);
            args.Handled = true;
        };

        _store = new SettingsStore();
        var settings = _store.Load();
        _manager = new FenceManager(_store, settings);

        _host = new HiddenHostWindow();
        MainWindow = _host;
        _host.Show();

        _manager.Start();
        AutostartService.SetEnabled(settings.StartWithWindows, GetExecutablePath());
        SetupTray();
        SetupHotkeys();

        var explorerWatch = new DispatcherTimer { Interval = TimeSpan.FromSeconds(8) };
        explorerWatch.Tick += (_, _) => _manager?.RePinAll();
        explorerWatch.Start();

        if (settings.Updates?.CheckOnStartup == true)
        {
            _ = CheckForUpdatesAsync(silentIfUpToDate: true);
        }
    }

    private void SetupTray()
    {
        _tray = new Forms.NotifyIcon
        {
            Visible = true,
            Text = "ASTRIX",
            Icon = LoadTrayIcon()
        };

        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Paramètres", null, (_, _) => OpenSettings());
        menu.Items.Add("Recherche (Ctrl+F)", null, (_, _) => _manager?.OpenSearch());
        menu.Items.Add("Nouvelle case", null, (_, _) => _manager?.CreateFence());
        menu.Items.Add("Auto-organiser", null, (_, _) => _manager?.AutoOrganizeDesktop());
        menu.Items.Add("Tidy (aperçu)", null, (_, _) => _manager?.RunTidyWithPreview());
        menu.Items.Add("Annuler le dernier Tidy", null, (_, _) => _manager?.UndoLastTidy());
        menu.Items.Add(new Forms.ToolStripSeparator());
        var profiles = menu.Items.Add("Profils") as Forms.ToolStripMenuItem;
        if (profiles is not null && _manager is not null)
        {
            foreach (var profile in _manager.Settings.Profiles)
            {
                var id = profile.Id;
                profiles.DropDownItems.Add(profile.Name, null, (_, _) => _manager.SwitchProfile(id));
            }
        }

        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("Afficher / masquer", null, (_, _) => _manager?.ToggleVisible());
        menu.Items.Add("Vérifier les mises à jour", null, (_, _) => _ = CheckForUpdatesAsync(silentIfUpToDate: false));
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("Quitter", null, (_, _) => ExitApp());
        _tray.ContextMenuStrip = menu;
        _tray.DoubleClick += (_, _) => OpenSettings();
    }

    private void SetupHotkeys()
    {
        if (_host is null || _manager is null) return;
        _hotkeys?.Dispose();
        _hotkeys = new HotkeyService(_host);
        _hotkeys.Start();
        var hk = _manager.Settings.Hotkeys;
        _hotkeys.Register(hk.NewFence, () => Dispatcher.Invoke(() => _manager.CreateFence()));
        _hotkeys.Register(hk.ToggleVisibility, () => Dispatcher.Invoke(() => _manager.ToggleVisible()));
        _hotkeys.Register(hk.AutoOrganize, () => Dispatcher.Invoke(() => _manager.AutoOrganizeDesktop()));
        _hotkeys.Register(hk.OpenSettings, () => Dispatcher.Invoke(OpenSettings));
        _hotkeys.Register(hk.Search, () => Dispatcher.Invoke(() => _manager.OpenSearch()));
        _hotkeys.Register(hk.Tidy, () => Dispatcher.Invoke(() => _manager.RunTidyWithPreview()));
    }

    private void OpenSettings()
    {
        if (_manager is null || _store is null) return;
        if (_settingsWindow is { IsVisible: true })
        {
            _settingsWindow.Activate();
            return;
        }

        _settingsWindow = new SettingsWindow(
            _manager.Settings,
            _store,
            onApplied: () =>
            {
                AutostartService.SetEnabled(_manager.Settings.StartWithWindows, GetExecutablePath());
                _manager.ReloadFrom(_manager.Settings);
                SetupHotkeys();
            },
            onNewFence: () => _manager.CreateFence(),
            onAutoOrganize: () => _manager.AutoOrganizeDesktop(),
            onApplyGlobals: () => _manager.ReloadFrom(_manager.Settings),
            onExitForUpdate: ExitApp);
        _settingsWindow.Closed += (_, _) => _settingsWindow = null;
        _settingsWindow.Show();
    }

    private async Task CheckForUpdatesAsync(bool silentIfUpToDate)
    {
        if (_manager is null) return;
        try
        {
            var service = new AppUpdateService(_manager.Settings.Updates ??= new UpdateSettings());
            var result = await service.CheckForUpdatesAsync().ConfigureAwait(true);
            if (!result.Success)
            {
                if (!silentIfUpToDate)
                {
                    MessageBox.Show(result.Message, "ASTRIX — Mises à jour", MessageBoxButton.OK, MessageBoxImage.Warning);
                }

                return;
            }

            if (!result.UpdateAvailable)
            {
                if (!silentIfUpToDate)
                {
                    MessageBox.Show(result.Message, "ASTRIX — Mises à jour", MessageBoxButton.OK, MessageBoxImage.Information);
                }

                return;
            }

            var notes = string.IsNullOrWhiteSpace(result.ReleaseNotes)
                ? ""
                : "\n\n" + result.ReleaseNotes.Trim();
            var answer = MessageBox.Show(
                $"{result.Message}\n\nTélécharger et installer maintenant ?{notes}",
                "ASTRIX — Mise à jour",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (answer != MessageBoxResult.Yes) return;

            var path = await service.DownloadInstallerAsync(result).ConfigureAwait(true);
            AppUpdateService.LaunchInstallerAndExit(path, ExitApp);
        }
        catch (Exception ex)
        {
            if (!silentIfUpToDate)
            {
                MessageBox.Show(ex.Message, "ASTRIX — Mises à jour", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    private void ExitApp()
    {
        _hotkeys?.Dispose();
        if (_tray is not null)
        {
            _tray.Visible = false;
            _tray.Dispose();
        }

        _manager?.Shutdown();
        _manager?.Dispose();
        _mutex?.ReleaseMutex();
        _mutex?.Dispose();
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _hotkeys?.Dispose();
        if (_tray is not null)
        {
            _tray.Visible = false;
            _tray.Dispose();
        }

        _manager?.Shutdown();
        _manager?.Dispose();
        base.OnExit(e);
    }

    private static string GetExecutablePath()
    {
        var path = Environment.ProcessPath;
        if (!string.IsNullOrWhiteSpace(path)) return path;
        return Path.Combine(AppContext.BaseDirectory, "Astrix.exe");
    }

    private static Icon LoadTrayIcon()
    {
        try
        {
            var logo = Path.Combine(AppContext.BaseDirectory, "assets", "astrix-logo.png");
            if (!File.Exists(logo))
            {
                logo = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "assets", "astrix-logo.png"));
            }

            if (File.Exists(logo))
            {
                using var stream = File.OpenRead(logo);
                using var bmp = new Bitmap(stream);
                return Icon.FromHandle(bmp.GetHicon());
            }
        }
        catch
        {
            // fall through
        }

        return SystemIcons.Application;
    }
}
