using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Astrix.Core.Models;

namespace Astrix.UI.Fences;

public partial class FenceEditWindow : Window
{
    private readonly FenceDefinition _definition;
    private readonly IReadOnlyList<ThemeDefinition> _themes;

    public FenceEditWindow(FenceDefinition definition, IReadOnlyList<ThemeDefinition> themes)
    {
        InitializeComponent();
        _definition = definition.EnsureDefaults();
        _themes = themes;

        TitleBox.Text = _definition.Title;
        WidthBox.Text = ((int)Math.Round(_definition.Bounds.Width)).ToString(CultureInfo.InvariantCulture);
        HeightBox.Text = ((int)Math.Round(_definition.Bounds.Height)).ToString(CultureInfo.InvariantCulture);
        OpacitySlider.Value = _definition.Opacity;
        GlowSlider.Value = _definition.GlowStrength;
        IconSlider.Value = _definition.IconSize;
        IconSizeLabel.Text = $"{_definition.IconSize} px";
        GhostCheck.IsChecked = _definition.GhostMode;
        BlurCheck.IsChecked = _definition.UseBlur;
        LockCheck.IsChecked = _definition.IsLocked;

        foreach (var theme in themes)
        {
            ThemeBox.Items.Add(new ComboBoxItem
            {
                Content = theme.Name,
                Tag = theme.Id,
                Foreground = System.Windows.Media.Brushes.White,
                Background = new System.Windows.Media.SolidColorBrush(
                    System.Windows.Media.Color.FromRgb(0x12, 0x15, 0x1A))
            });
        }

        ThemeBox.SelectedItem = ThemeBox.Items.Cast<ComboBoxItem>()
            .FirstOrDefault(i => Equals(i.Tag, _definition.ThemeId)) ?? ThemeBox.Items[0];

        var tab = _definition.GetActiveTab();
        FilterBox.Text = tab is null ? string.Empty : string.Join(';', tab.FilterPatterns);
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        _definition.Title = string.IsNullOrWhiteSpace(TitleBox.Text) ? _definition.Title : TitleBox.Text.Trim();
        _definition.Opacity = OpacitySlider.Value;
        _definition.GlowStrength = GlowSlider.Value;
        _definition.IconSize = (int)IconSlider.Value;
        _definition.GhostMode = GhostCheck.IsChecked == true;
        _definition.UseBlur = BlurCheck.IsChecked == true;
        _definition.IsLocked = LockCheck.IsChecked == true;

        if (TryParseSize(WidthBox.Text, out var width))
        {
            _definition.Bounds.Width = Math.Clamp(width, 180, 4000);
        }

        if (TryParseSize(HeightBox.Text, out var height))
        {
            _definition.Bounds.Height = Math.Clamp(height, 120, 3000);
        }

        if (ThemeBox.SelectedItem is ComboBoxItem { Tag: string themeId })
        {
            _definition.ThemeId = themeId;
        }

        var tab = _definition.GetActiveTab();
        if (tab is not null)
        {
            tab.FilterPatterns = FilterBox.Text
                .Split([';', '|'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .ToList();
        }

        DialogResult = true;
        Close();
    }

    private static bool TryParseSize(string text, out double value) =>
        double.TryParse(text.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out value)
        || double.TryParse(text.Trim(), NumberStyles.Number, CultureInfo.CurrentCulture, out value);

    private void IconSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (IconSizeLabel is not null)
        {
            IconSizeLabel.Text = $"{(int)IconSlider.Value} px";
        }
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
