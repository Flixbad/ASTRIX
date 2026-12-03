using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Media;
using Astrix.Shell.Shell;

namespace Astrix.UI.ViewModels;

public sealed class DesktopItemViewModel : INotifyPropertyChanged
{
    private ImageSource? _icon;
    private string _displayName = string.Empty;
    private bool _isSelected;

    public required string Path { get; init; }

    public string DisplayName
    {
        get => _displayName;
        set { _displayName = value; OnPropertyChanged(); }
    }

    public ImageSource? Icon
    {
        get => _icon;
        set { _icon = value; OnPropertyChanged(); }
    }

    public bool IsDirectory { get; init; }

    public bool IsSelected
    {
        get => _isSelected;
        set { _isSelected = value; OnPropertyChanged(); }
    }

    public static DesktopItemViewModel FromPath(string path, int iconSize)
    {
        var isDir = System.IO.Directory.Exists(path);
        return new DesktopItemViewModel
        {
            Path = path,
            IsDirectory = isDir,
            DisplayName = ShellIconService.GetDisplayName(path),
            Icon = ShellIconService.GetIcon(path, iconSize)
        };
    }

    public static DesktopItemViewModel FromDesktopItem(DesktopItem item, int iconSize) =>
        new()
        {
            Path = item.Path,
            IsDirectory = item.IsDirectory,
            DisplayName = item.Name,
            Icon = ShellIconService.GetIcon(item.Path, iconSize)
        };

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
