using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Astrix.Core.Models;
using Astrix.Core.Services;
using Microsoft.Win32;

namespace Astrix.UI.Settings;

public partial class SettingsWindow : Window
{
    private readonly AppSettings _settings;
    private readonly SettingsStore _store;
    private readonly ObservableCollection<OrganizeRule> _rules;
    private readonly Action _onApplied;
    private readonly Action _onNewFence;
    private readonly Action _onAutoOrganize;
    private readonly Action? _onApplyGlobals;
    private readonly Action? _onExitForUpdate;
    private bool _checkingUpdates;

    public SettingsWindow(
        AppSettings settings,
        SettingsStore store,
        Action onApplied,
        Action onNewFence,
        Action onAutoOrganize,
        Action? onApplyGlobals = null,
        Action? onExitForUpdate = null)
    {
        InitializeComponent();
        _settings = settings;
        _store = store;
        _onApplied = onApplied;
        _onNewFence = onNewFence;
        _onAutoOrganize = onAutoOrganize;
        _onApplyGlobals = onApplyGlobals;
        _onExitForUpdate = onExitForUpdate;
        _rules = new ObservableCollection<OrganizeRule>(settings.Rules.Select(r => r.Clone()));

        SidebarVersion.Text = $"v{AppVersion.Current}";
        VersionLabel.Text = $"Version {AppVersion.Current} · Windows 10 / 11 · .NET 8";
        settings.Updates ??= new UpdateSettings();
        CheckUpdatesStartupCheck.IsChecked = settings.Updates.CheckOnStartup;
        if (!string.IsNullOrEmpty(settings.Updates.GitHubToken))
            GitHubTokenBox.Password = settings.Updates.GitHubToken;

        StartWithWindowsCheck.IsChecked = settings.StartWithWindows;
        HideDesktopIconsCheck.IsChecked = settings.HideDesktopIcons;
        AutoOrganizeLiveCheck.IsChecked = settings.AutoOrganizeLive;
        FencesVisibleCheck.IsChecked = settings.FencesVisible;
        RulesList.ItemsSource = _rules;

        HotkeyNew.Text = settings.Hotkeys.NewFence;
        HotkeyToggle.Text = settings.Hotkeys.ToggleVisibility;
        HotkeyOrganize.Text = settings.Hotkeys.AutoOrganize;
        HotkeySettings.Text = settings.Hotkeys.OpenSettings;
        HotkeySearch.Text = settings.Hotkeys.Search;
        HotkeyTidy.Text = settings.Hotkeys.Tidy;
        RefreshAllHotkeyChips();

        SnapCheck.IsChecked = settings.SnapToGrid;
        AnimationsCheck.IsChecked = settings.EnableAnimations;
        GridSizeSlider.Value = settings.GridSize;
        GridSizeLabel.Text = $"{settings.GridSize} px";

        var defaults = settings.GlobalDefaults ??= new GlobalFenceDefaults();
        GlobalIconSlider.Value = defaults.IconSize;
        GlobalOpacitySlider.Value = defaults.Opacity;
        GlobalGlowSlider.Value = defaults.GlowStrength;
        GlobalGhostCheck.IsChecked = defaults.GhostMode;
        GlobalBlurCheck.IsChecked = defaults.UseBlur;
        GlobalIconSizeLabel.Text = $"{defaults.IconSize} px";
        GlobalOpacityLabel.Text = $"{defaults.Opacity:0.##}";
        GlobalGlowLabel.Text = $"{defaults.GlowStrength:0.##}";

        var themes = ThemeDefinition.BuiltIn.Concat(settings.CustomThemes).ToList();
        foreach (var theme in themes)
        {
            ThemeCombo.Items.Add(new ComboBoxItem { Content = theme.Name, Tag = theme.Id });
        }

        ThemeCombo.SelectedItem = ThemeCombo.Items.Cast<ComboBoxItem>()
            .FirstOrDefault(i => Equals(i.Tag, settings.ActiveThemeId)) ?? ThemeCombo.Items[0];
        ThemeCombo.SelectionChanged += (_, _) => UpdateThemePreview();
        UpdateThemePreview();
        ShowPanel("general");
    }

    private void Nav_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string tag })
            ShowPanel(tag);
    }

    private void ShowPanel(string tag)
    {
        PanelGeneral.Visibility = tag == "general" ? Visibility.Visible : Visibility.Collapsed;
        PanelAppearance.Visibility = tag == "appearance" ? Visibility.Visible : Visibility.Collapsed;
        PanelRules.Visibility = tag == "rules" ? Visibility.Visible : Visibility.Collapsed;
        PanelHotkeys.Visibility = tag == "hotkeys" ? Visibility.Visible : Visibility.Collapsed;
        PanelAbout.Visibility = tag == "about" ? Visibility.Visible : Visibility.Collapsed;
        HighlightNav(tag);
    }

    private void HighlightNav(string tag)
    {
        foreach (var btn in new[] { NavGeneral, NavAppearance, NavRules, NavHotkeys, NavAbout })
        {
            var active = Equals(btn.Tag, tag);
            btn.Background = active
                ? new SolidColorBrush(Color.FromArgb(0x22, 0x00, 0xAE, 0xEF))
                : Brushes.Transparent;
            btn.Foreground = active
                ? new SolidColorBrush(Color.FromRgb(0x4D, 0xD2, 0xFF))
                : new SolidColorBrush(Color.FromRgb(0x8B, 0x95, 0xA7));
        }
    }

    private void UpdateThemePreview()
    {
        if (ThemeCombo.SelectedItem is not ComboBoxItem { Tag: string id }) return;
        var theme = _settings.ResolveTheme(id);
        ThemePreview.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(theme.Background)!);
        ThemePreview.BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(theme.Border)!);
        ThemePreviewText.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString(theme.Accent)!);
    }

    private void NewFence_Click(object sender, RoutedEventArgs e) => _onNewFence();

    private void AutoOrganize_Click(object sender, RoutedEventArgs e) => _onAutoOrganize();

    private void AddRule_Click(object sender, RoutedEventArgs e)
    {
        _rules.Add(new OrganizeRule
        {
            Name = "Nouvelle règle",
            Pattern = "*.*",
            Priority = 100,
            Enabled = true
        });
    }

    private void RemoveRule_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: OrganizeRule rule })
            _rules.Remove(rule);
    }

    private void Donate_Click(object sender, RoutedEventArgs e)
    {
        Process.Start(new ProcessStartInfo
        {
            FileName = "https://paypal.me/EvanBuland",
            UseShellExecute = true
        });
    }

    private void Hotkey_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (sender is TextBox box && box.Tag is string chipName)
        {
            var chips = FindName(chipName) as StackPanel;
            if (chips is not null)
                RenderHotkeyChips(chips, box.Text);
        }
    }

    private void RefreshAllHotkeyChips()
    {
        RenderHotkeyChips(HotkeyNewChips, HotkeyNew.Text);
        RenderHotkeyChips(HotkeyToggleChips, HotkeyToggle.Text);
        RenderHotkeyChips(HotkeyOrganizeChips, HotkeyOrganize.Text);
        RenderHotkeyChips(HotkeySettingsChips, HotkeySettings.Text);
        RenderHotkeyChips(HotkeySearchChips, HotkeySearch.Text);
        RenderHotkeyChips(HotkeyTidyChips, HotkeyTidy.Text);
    }

    private static void RenderHotkeyChips(StackPanel host, string? gesture)
    {
        host.Children.Clear();
        if (string.IsNullOrWhiteSpace(gesture)) return;

        foreach (var part in gesture.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var chip = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(0x12, 0x18, 0x20)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(0x44, 0x00, 0xAE, 0xEF)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(2),
                Padding = new Thickness(8, 4, 8, 4),
                Margin = new Thickness(0, 0, 6, 0),
                Child = new TextBlock
                {
                    Text = part,
                    Foreground = new SolidColorBrush(Color.FromRgb(0x4D, 0xD2, 0xFF)),
                    FontWeight = FontWeights.SemiBold,
                    FontSize = 11
                }
            };
            host.Children.Add(chip);
        }
    }

    private void GlobalIconSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (GlobalIconSizeLabel is not null)
            GlobalIconSizeLabel.Text = $"{(int)GlobalIconSlider.Value} px";
    }

    private void GlobalOpacitySlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (GlobalOpacityLabel is not null)
            GlobalOpacityLabel.Text = $"{GlobalOpacitySlider.Value:0.##}";
    }

    private void GlobalGlowSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (GlobalGlowLabel is not null)
            GlobalGlowLabel.Text = $"{GlobalGlowSlider.Value:0.##}";
    }

    private void GridSizeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (GridSizeLabel is not null)
            GridSizeLabel.Text = $"{(int)GridSizeSlider.Value} px";
    }

    private void ApplyGlobals_Click(object sender, RoutedEventArgs e)
    {
        SaveGlobalDefaultsFromUi();
        foreach (var fence in _settings.Fences)
        {
            _settings.GlobalDefaults.ApplyTo(fence);
            if (ThemeCombo.SelectedItem is ComboBoxItem { Tag: string themeId })
                fence.ThemeId = themeId;
        }

        _store.Save(_settings);
        _onApplyGlobals?.Invoke();
        _onApplied();
        MessageBox.Show("Réglages appliqués à toutes les cases.", "ASTRIX", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void Export_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            Filter = "ASTRIX config (*.json)|*.json",
            FileName = "astrix-settings.json"
        };
        if (dialog.ShowDialog() == true)
            File.WriteAllText(dialog.FileName, _store.Export(_settings));
    }

    private void Import_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = "ASTRIX config (*.json)|*.json" };
        if (dialog.ShowDialog() != true) return;
        var imported = _store.Import(File.ReadAllText(dialog.FileName));
        if (imported is null)
        {
            MessageBox.Show("Fichier de configuration invalide.", "ASTRIX", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        _settings.Fences = imported.Fences;
        _settings.Rules = imported.Rules;
        _settings.Hotkeys = imported.Hotkeys;
        _settings.ActiveThemeId = imported.ActiveThemeId;
        _settings.StartWithWindows = imported.StartWithWindows;
        _settings.HideDesktopIcons = imported.HideDesktopIcons;
        _settings.AutoOrganizeLive = imported.AutoOrganizeLive;
        _settings.GlobalDefaults = imported.GlobalDefaults ?? new GlobalFenceDefaults();
        _settings.CustomThemes = imported.CustomThemes;
        _store.Save(_settings);
        _onApplied();
        Close();
    }

    private void Apply_Click(object sender, RoutedEventArgs e)
    {
        _settings.StartWithWindows = StartWithWindowsCheck.IsChecked == true;
        _settings.HideDesktopIcons = HideDesktopIconsCheck.IsChecked == true;
        _settings.AutoOrganizeLive = AutoOrganizeLiveCheck.IsChecked == true;
        _settings.FencesVisible = FencesVisibleCheck.IsChecked == true;
        _settings.Rules = _rules.Select(r => r.Clone()).ToList();
        _settings.Hotkeys.NewFence = HotkeyNew.Text.Trim();
        _settings.Hotkeys.ToggleVisibility = HotkeyToggle.Text.Trim();
        _settings.Hotkeys.AutoOrganize = HotkeyOrganize.Text.Trim();
        _settings.Hotkeys.OpenSettings = HotkeySettings.Text.Trim();
        _settings.Hotkeys.Search = HotkeySearch.Text.Trim();
        _settings.Hotkeys.Tidy = HotkeyTidy.Text.Trim();
        _settings.SnapToGrid = SnapCheck.IsChecked == true;
        _settings.EnableAnimations = AnimationsCheck.IsChecked == true;
        _settings.GridSize = (int)GridSizeSlider.Value;
        SaveUpdateSettingsFromUi();
        SaveGlobalDefaultsFromUi();
        if (ThemeCombo.SelectedItem is ComboBoxItem { Tag: string themeId })
            _settings.ActiveThemeId = themeId;

        _store.Save(_settings);
        _onApplied();
    }

    private void SaveGlobalDefaultsFromUi()
    {
        _settings.GlobalDefaults ??= new GlobalFenceDefaults();
        _settings.GlobalDefaults.IconSize = (int)GlobalIconSlider.Value;
        _settings.GlobalDefaults.Opacity = GlobalOpacitySlider.Value;
        _settings.GlobalDefaults.GlowStrength = GlobalGlowSlider.Value;
        _settings.GlobalDefaults.GhostMode = GlobalGhostCheck.IsChecked == true;
        _settings.GlobalDefaults.UseBlur = GlobalBlurCheck.IsChecked == true;
    }

    private void SaveUpdateSettingsFromUi()
    {
        _settings.Updates ??= new UpdateSettings();
        _settings.Updates.CheckOnStartup = CheckUpdatesStartupCheck.IsChecked == true;
        var token = GitHubTokenBox.Password.Trim();
        _settings.Updates.GitHubToken = string.IsNullOrEmpty(token) ? null : token;
    }

    private async void CheckUpdates_Click(object sender, RoutedEventArgs e)
    {
        if (_checkingUpdates) return;
        _checkingUpdates = true;
        UpdateStatusLabel.Text = "Vérification en cours…";
        SaveUpdateSettingsFromUi();
        _store.Save(_settings);

        try
        {
            var service = new AppUpdateService(_settings.Updates);
            var result = await service.CheckForUpdatesAsync().ConfigureAwait(true);
            UpdateStatusLabel.Text = result.Message;
            if (!result.Success || !result.UpdateAvailable)
                return;

            var notes = string.IsNullOrWhiteSpace(result.ReleaseNotes)
                ? ""
                : "\n\n" + result.ReleaseNotes.Trim();
            var answer = MessageBox.Show(
                $"{result.Message}\n\nTélécharger et installer maintenant ?{notes}",
                "ASTRIX — Mise à jour",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (answer != MessageBoxResult.Yes) return;

            UpdateStatusLabel.Text = "Téléchargement…";
            var progress = new Progress<double>(p =>
                UpdateStatusLabel.Text = $"Téléchargement… {(int)(p * 100)} %");
            var path = await service.DownloadInstallerAsync(result, progress).ConfigureAwait(true);
            UpdateStatusLabel.Text = "Lancement de l’installateur…";
            AppUpdateService.LaunchInstallerAndExit(path, () => _onExitForUpdate?.Invoke());
        }
        catch (Exception ex)
        {
            UpdateStatusLabel.Text = $"Erreur : {ex.Message}";
        }
        finally
        {
            _checkingUpdates = false;
        }
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
