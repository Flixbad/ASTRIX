using System.Collections.ObjectModel;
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

    public SettingsWindow(
        AppSettings settings,
        SettingsStore store,
        Action onApplied,
        Action onNewFence,
        Action onAutoOrganize,
        Action? onApplyGlobals = null)
    {
        InitializeComponent();
        _settings = settings;
        _store = store;
        _onApplied = onApplied;
        _onNewFence = onNewFence;
        _onAutoOrganize = onAutoOrganize;
        _onApplyGlobals = onApplyGlobals;
        _rules = new ObservableCollection<OrganizeRule>(settings.Rules.Select(r => r.Clone()));

        StartWithWindowsCheck.IsChecked = settings.StartWithWindows;
        HideDesktopIconsCheck.IsChecked = settings.HideDesktopIcons;
        AutoOrganizeLiveCheck.IsChecked = settings.AutoOrganizeLive;
        FencesVisibleCheck.IsChecked = settings.FencesVisible;
        RulesGrid.ItemsSource = _rules;

        HotkeyNew.Text = settings.Hotkeys.NewFence;
        HotkeyToggle.Text = settings.Hotkeys.ToggleVisibility;
        HotkeyOrganize.Text = settings.Hotkeys.AutoOrganize;
        HotkeySettings.Text = settings.Hotkeys.OpenSettings;
        HotkeySearch.Text = settings.Hotkeys.Search;
        HotkeyTidy.Text = settings.Hotkeys.Tidy;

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
        {
            ShowPanel(tag);
        }
    }

    private void ShowPanel(string tag)
    {
        PanelGeneral.Visibility = tag == "general" ? Visibility.Visible : Visibility.Collapsed;
        PanelAppearance.Visibility = tag == "appearance" ? Visibility.Visible : Visibility.Collapsed;
        PanelRules.Visibility = tag == "rules" ? Visibility.Visible : Visibility.Collapsed;
        PanelHotkeys.Visibility = tag == "hotkeys" ? Visibility.Visible : Visibility.Collapsed;
        PanelAbout.Visibility = tag == "about" ? Visibility.Visible : Visibility.Collapsed;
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
            {
                fence.ThemeId = themeId;
            }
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
        {
            File.WriteAllText(dialog.FileName, _store.Export(_settings));
        }
    }

    private void Import_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Filter = "ASTRIX config (*.json)|*.json"
        };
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
        SaveGlobalDefaultsFromUi();
        if (ThemeCombo.SelectedItem is ComboBoxItem { Tag: string themeId })
        {
            _settings.ActiveThemeId = themeId;
        }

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

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
