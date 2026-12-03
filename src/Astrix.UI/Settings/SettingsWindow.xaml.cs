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

    public SettingsWindow(
        AppSettings settings,
        SettingsStore store,
        Action onApplied,
        Action onNewFence,
        Action onAutoOrganize)
    {
        InitializeComponent();
        _settings = settings;
        _store = store;
        _onApplied = onApplied;
        _onNewFence = onNewFence;
        _onAutoOrganize = onAutoOrganize;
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
        if (ThemeCombo.SelectedItem is ComboBoxItem { Tag: string themeId })
        {
            _settings.ActiveThemeId = themeId;
        }

        _store.Save(_settings);
        _onApplied();
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
