using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Astrix.Core.Models;
using Astrix.Core.Services;
using Astrix.Shell.Desktop;
using Astrix.Shell.Shell;
using Stretch = System.Windows.Media.Stretch;
using Astrix.UI.Dialogs;
using Astrix.UI.ViewModels;
using DragEventArgs = System.Windows.DragEventArgs;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using MouseEventArgs = System.Windows.Input.MouseEventArgs;
using Point = System.Windows.Point;

namespace Astrix.UI.Fences;

public partial class FenceWindow : Window
{
    private readonly ObservableCollection<DesktopItemViewModel> _items = [];
    private FileSystemWatcher? _watcher;
    private readonly DispatcherTimer _reloadTimer;
    private Point _dragStart;
    private DesktopItemViewModel? _dragItem;
    private bool _isDraggingWindow;
    private double _rolledHeight = 280;
    private bool _ghostDimmed;

    public FenceDefinition Definition { get; private set; }
    public bool SnapEnabled { get; set; } = true;
    public int GridSize { get; set; } = 20;
    public bool AnimationsEnabled { get; set; } = true;

    public event Action<FenceWindow>? Changed;
    public event Action<FenceWindow>? RequestEdit;
    public event Action<FenceWindow>? RequestDelete;
    public event Action<FenceWindow, string, string?>? ItemTransferRequested;

    public FenceWindow(FenceDefinition definition)
    {
        InitializeComponent();
        Definition = definition.EnsureDefaults();
        ItemsHost.ItemsSource = _items;
        _reloadTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        _reloadTimer.Tick += (_, _) =>
        {
            _reloadTimer.Stop();
            ReloadItems();
        };

        Loaded += OnLoaded;
        LocationChanged += (_, _) => PersistGeometry();
        SizeChanged += (_, _) => PersistGeometry();
        Closed += (_, _) => DisposeWatcher();
        Opacity = 0;
    }

    public void ApplyDefinition(FenceDefinition definition, ThemeDefinition theme)
    {
        Definition = definition.EnsureDefaults();
        TitleText.Text = Definition.Title;
        ApplyTheme(theme);
        ApplyGeometry();
        BuildTabs();
        ReloadItems();
        SetupWatcher();
        ApplyGhostState(force: true);
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        DesktopWindowService.PinToDesktop(this);
        ApplyGeometry();
        BuildTabs();
        ReloadItems();
        SetupWatcher();
        ApplyBackground();
        if (Definition.UseBlur)
        {
            AcrylicService.TryEnableAcrylic(this, true);
        }

        ApplyGhostState(force: true);
        PlayOpenAnimation();
    }

    private void ApplyTheme(ThemeDefinition theme)
    {
        var bg = (Color)ColorConverter.ConvertFromString(theme.Background)!;
        var accent = (Color)ColorConverter.ConvertFromString(theme.Accent)!;
        var text = (Color)ColorConverter.ConvertFromString(theme.Text)!;
        var title = (Color)ColorConverter.ConvertFromString(theme.TitleBar)!;
        var border = (Color)ColorConverter.ConvertFromString(theme.Border)!;

        RootBorder.Background = new SolidColorBrush(bg);
        RootBorder.BorderBrush = new SolidColorBrush(border);
        TitleBar.Background = new SolidColorBrush(title);
        TitleText.Foreground = new SolidColorBrush(text);
        GlowEffect.Color = accent;
        GlowEffect.Opacity = Definition.GlowStrength * 0.7;
        if (!AnimationsEnabled || Opacity > 0.05)
        {
            Opacity = Definition.Opacity;
        }

        ApplyBackground();
        if (IsLoaded)
        {
            AcrylicService.TryEnableAcrylic(this, Definition.UseBlur);
        }
    }

    private void ApplyBackground()
    {
        string? imagePath = null;
        if (Definition.MatchWallpaper)
        {
            imagePath = WallpaperService.GetWallpaperPath();
        }
        else if (!string.IsNullOrWhiteSpace(Definition.BackgroundImagePath) && File.Exists(Definition.BackgroundImagePath))
        {
            imagePath = Definition.BackgroundImagePath;
        }

        if (imagePath is null)
        {
            return;
        }

        try
        {
            var bmp = new System.Windows.Media.Imaging.BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
            bmp.UriSource = new Uri(imagePath);
            bmp.EndInit();
            bmp.Freeze();
            RootBorder.Background = new ImageBrush(bmp)
            {
                Stretch = Stretch.UniformToFill,
                Opacity = 0.35
            };
        }
        catch
        {
            // keep theme background
        }
    }

    private void PlayOpenAnimation()
    {
        if (!AnimationsEnabled)
        {
            Opacity = Definition.Opacity;
            return;
        }

        var anim = new System.Windows.Media.Animation.DoubleAnimation
        {
            From = 0,
            To = Definition.Opacity,
            Duration = TimeSpan.FromMilliseconds(220),
            EasingFunction = new System.Windows.Media.Animation.QuadraticEase
            {
                EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut
            }
        };
        BeginAnimation(OpacityProperty, anim);
    }

    private void PlayRollAnimation(bool rolledUp)
    {
        if (!AnimationsEnabled) return;
        var anim = new System.Windows.Media.Animation.DoubleAnimation
        {
            To = rolledUp ? Math.Max(42, TitleBar.ActualHeight + 8) : Definition.Bounds.Height,
            Duration = TimeSpan.FromMilliseconds(180),
            EasingFunction = new System.Windows.Media.Animation.QuadraticEase()
        };
        BeginAnimation(HeightProperty, anim);
    }

    private void ApplyGeometry()
    {
        Left = Definition.Bounds.X;
        Top = Definition.Bounds.Y;
        Width = Definition.Bounds.Width;
        if (Definition.IsRolledUp)
        {
            _rolledHeight = Math.Max(Definition.Bounds.Height, 160);
            Height = TitleBar.ActualHeight > 0 ? TitleBar.ActualHeight + 8 : 42;
            ContentScroller.Visibility = Visibility.Collapsed;
            TabsScroller.Visibility = Visibility.Collapsed;
            EmptyState.Visibility = Visibility.Collapsed;
            SetRollIcon(rolledUp: true);
        }
        else
        {
            Height = Definition.Bounds.Height;
            ContentScroller.Visibility = Visibility.Visible;
            TabsScroller.Visibility = Visibility.Visible;
            SetRollIcon(rolledUp: false);
            UpdateEmptyState();
        }

        SetResizeHandlesVisible(!(Definition.IsLocked || Definition.IsRolledUp));
    }

    private void SetResizeHandlesVisible(bool visible)
    {
        var vis = visible ? Visibility.Visible : Visibility.Collapsed;
        ResizeLeft.Visibility = vis;
        ResizeRight.Visibility = vis;
        ResizeTop.Visibility = vis;
        ResizeBottom.Visibility = vis;
        ResizeTopLeft.Visibility = vis;
        ResizeTopRight.Visibility = vis;
        ResizeBottomLeft.Visibility = vis;
        ResizeBottomRight.Visibility = vis;
        CropFrame.Opacity = visible && IsMouseOver ? 1 : 0;
    }

    private void SetRollIcon(bool rolledUp)
    {
        if (RollIcon is null) return;
        RollIcon.Data = Geometry.Parse(rolledUp ? "M5,2 L11,8 L5,14" : "M2,5 L8,11 L14,5");
    }

    private void UpdateEmptyState()
    {
        if (EmptyState is null || ContentScroller is null) return;
        var show = ContentScroller.Visibility == Visibility.Visible && _items.Count == 0;
        EmptyState.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
    }

    private void BuildTabs()
    {
        TabsPanel.Children.Clear();
        foreach (var tab in Definition.Tabs)
        {
            var active = tab.Id == Definition.ActiveTabId;
            var btn = new Button
            {
                Content = tab.Name,
                Tag = tab.Id,
                Margin = new Thickness(0, 0, 6, 0),
                Padding = new Thickness(12, 5, 12, 5),
                Cursor = Cursors.Hand,
                BorderThickness = new Thickness(1),
                FontFamily = new FontFamily("pack://application:,,,/Astrix.UI;component/Fonts/#Manrope"),
                FontWeight = FontWeights.SemiBold,
                FontSize = 11,
                Background = active
                    ? new SolidColorBrush(Color.FromArgb(70, 0, 174, 239))
                    : new SolidColorBrush(Color.FromArgb(20, 0, 174, 239)),
                Foreground = active
                    ? new SolidColorBrush(Color.FromRgb(77, 210, 255))
                    : new SolidColorBrush(Color.FromRgb(200, 208, 220)),
                BorderBrush = active
                    ? new SolidColorBrush(Color.FromRgb(0, 174, 239))
                    : new SolidColorBrush(Color.FromArgb(80, 0, 174, 239))
            };
            btn.Click += (_, _) =>
            {
                Definition.ActiveTabId = tab.Id;
                BuildTabs();
                ReloadItems();
                Changed?.Invoke(this);
            };
            TabsPanel.Children.Add(btn);
        }

        var add = new Button
        {
            Content = "+",
            Width = 28,
            Height = 26,
            Padding = new Thickness(0),
            Cursor = Cursors.Hand,
            ToolTip = "Ajouter un onglet",
            FontWeight = FontWeights.Bold,
            Background = Brushes.Transparent,
            Foreground = new SolidColorBrush(Color.FromRgb(0, 174, 239)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(100, 0, 174, 239)),
            BorderThickness = new Thickness(1)
        };
        add.Click += (_, _) =>
        {
            var tab = new TabDefinition { Name = $"Onglet {Definition.Tabs.Count + 1}" };
            Definition.Tabs.Add(tab);
            Definition.ActiveTabId = tab.Id;
            BuildTabs();
            ReloadItems();
            Changed?.Invoke(this);
        };
        TabsPanel.Children.Add(add);
    }

    public void ReloadItems()
    {
        _items.Clear();
        var tab = Definition.GetActiveTab();
        if (tab is null) return;

        IEnumerable<DesktopItemViewModel> source;
        if (!string.IsNullOrWhiteSpace(Definition.PortalPath) && Directory.Exists(Definition.PortalPath))
        {
            var filter = tab.FilterPatterns.Count > 0 ? string.Join(';', tab.FilterPatterns) : null;
            source = DesktopFolderService.ListFolder(Definition.PortalPath, filter)
                .Select(i => DesktopItemViewModel.FromDesktopItem(i, Definition.IconSize));
        }
        else
        {
            source = tab.ItemPaths
                .Where(p => File.Exists(p) || Directory.Exists(p))
                .Select(p => DesktopItemViewModel.FromPath(p, Definition.IconSize));
        }

        var query = Definition.LocalSearchQuery?.Trim();
        if (!string.IsNullOrWhiteSpace(query))
        {
            source = source.Where(i =>
                i.DisplayName.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                Path.GetFileName(i.Path).Contains(query, StringComparison.OrdinalIgnoreCase));
        }

        foreach (var item in source)
        {
            _items.Add(item);
        }

        UpdateEmptyState();
    }

    public void ApplySearchFilter(string? query)
    {
        Definition.LocalSearchQuery = query ?? string.Empty;
        ReloadItems();
    }

    private void SetupWatcher()
    {
        DisposeWatcher();
        if (string.IsNullOrWhiteSpace(Definition.PortalPath) || !Directory.Exists(Definition.PortalPath))
        {
            return;
        }

        _watcher = new FileSystemWatcher(Definition.PortalPath)
        {
            IncludeSubdirectories = false,
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite
        };
        _watcher.Created += (_, _) => QueueReload();
        _watcher.Deleted += (_, _) => QueueReload();
        _watcher.Renamed += (_, _) => QueueReload();
        _watcher.Changed += (_, _) => QueueReload();
        _watcher.EnableRaisingEvents = true;
    }

    private void QueueReload() => Dispatcher.InvokeAsync(() =>
    {
        _reloadTimer.Stop();
        _reloadTimer.Start();
    });

    private void DisposeWatcher()
    {
        if (_watcher is null) return;
        _watcher.EnableRaisingEvents = false;
        _watcher.Dispose();
        _watcher = null;
    }

    private void PersistGeometry()
    {
        if (!IsLoaded || Definition.IsRolledUp) return;

        var x = Left;
        var y = Top;
        var w = Width;
        var h = Height;
        if (SnapEnabled)
        {
            (x, y, w, h) = SnapService.SnapRect(x, y, w, h, Math.Max(8, GridSize));
            if (Math.Abs(Left - x) > 0.5 || Math.Abs(Top - y) > 0.5 ||
                Math.Abs(Width - w) > 0.5 || Math.Abs(Height - h) > 0.5)
            {
                Left = x;
                Top = y;
                Width = w;
                Height = h;
            }
        }

        Definition.Bounds.X = x;
        Definition.Bounds.Y = y;
        Definition.Bounds.Width = w;
        Definition.Bounds.Height = h;
        Definition.MonitorId = MonitorLayout.FindMonitorId(Left + Width / 2, Top + 20, MonitorService.GetMonitors());
        Changed?.Invoke(this);
    }

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (Definition.IsLocked) return;
        if (e.ClickCount == 2)
        {
            ToggleRollUp();
            return;
        }

        _isDraggingWindow = true;
        DragMove();
        _isDraggingWindow = false;
        PersistGeometry();
    }

    private void TitleBar_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_isDraggingWindow) PersistGeometry();
    }

    private void RollButton_Click(object sender, RoutedEventArgs e) => ToggleRollUp();

    private void ToggleRollUp()
    {
        if (!Definition.IsRolledUp)
        {
            _rolledHeight = Height;
            Definition.Bounds.Height = Height;
            Definition.IsRolledUp = true;
            PlayRollAnimation(true);
        }
        else
        {
            Definition.IsRolledUp = false;
            Definition.Bounds.Height = Math.Max(_rolledHeight, 160);
            PlayRollAnimation(false);
        }

        ApplyGeometry();
        Changed?.Invoke(this);
    }

    private void MenuButton_Click(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu
        {
            PlacementTarget = MenuButton,
            Placement = PlacementMode.Bottom
        };
        if (TryFindResource(typeof(ContextMenu)) is Style menuStyle)
            menu.Style = menuStyle;

        menu.Items.Add(CreateMenu("Modifier la case…", () => RequestEdit?.Invoke(this)));
        menu.Items.Add(CreateMenu(Definition.IsLocked ? "Déverrouiller" : "Verrouiller", () =>
        {
            Definition.IsLocked = !Definition.IsLocked;
            ApplyGeometry();
            Changed?.Invoke(this);
        }));
        menu.Items.Add(CreateMenu(Definition.GhostMode ? "Désactiver Ghost" : "Activer Ghost", () =>
        {
            Definition.GhostMode = !Definition.GhostMode;
            ApplyGhostState(force: true);
            Changed?.Invoke(this);
        }));
        menu.Items.Add(new Separator());
        menu.Items.Add(CreateMenu("Portail : Bureau", () => SetPortal(DesktopFolderService.GetUserDesktopPath())));
        menu.Items.Add(CreateMenu("Portail : Téléchargements", () => SetPortal(DesktopFolderService.GetDownloadsPath())));
        menu.Items.Add(CreateMenu("Choisir un dossier portail…", ChoosePortalFolder));
        menu.Items.Add(CreateMenu("Retirer le portail", () =>
        {
            Definition.PortalPath = null;
            SetupWatcher();
            ReloadItems();
            Changed?.Invoke(this);
        }));
        menu.Items.Add(new Separator());
        menu.Items.Add(CreateMenu(Definition.MatchWallpaper ? "Désactiver fond wallpaper" : "Fond = wallpaper", () =>
        {
            Definition.MatchWallpaper = !Definition.MatchWallpaper;
            if (Definition.MatchWallpaper) Definition.BackgroundImagePath = null;
            ApplyBackground();
            Changed?.Invoke(this);
        }));
        menu.Items.Add(CreateMenu("Choisir une image de fond…", ChooseBackgroundImage));
        menu.Items.Add(CreateMenu("Retirer le fond", () =>
        {
            Definition.BackgroundImagePath = null;
            Definition.MatchWallpaper = false;
            ApplyDefinition(Definition, ThemeDefinition.GetOrDefault(Definition.ThemeId));
            Changed?.Invoke(this);
        }));
        menu.Items.Add(new Separator());
        menu.Items.Add(CreateMenu("Supprimer la case", () => RequestDelete?.Invoke(this)));
        menu.IsOpen = true;
    }

    private void ChooseBackgroundImage()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Filter = "Images|*.png;*.jpg;*.jpeg;*.webp;*.bmp"
        };
        if (dialog.ShowDialog() == true)
        {
            Definition.BackgroundImagePath = dialog.FileName;
            Definition.MatchWallpaper = false;
            ApplyBackground();
            Changed?.Invoke(this);
        }
    }

    private void SetPortal(string path)
    {
        Definition.PortalPath = path;
        SetupWatcher();
        ReloadItems();
        Changed?.Invoke(this);
    }

    private void ChoosePortalFolder()
    {
        var path = FolderPicker.PickFolder("Choisir un dossier à afficher dans la case");
        if (!string.IsNullOrWhiteSpace(path))
        {
            SetPortal(path);
        }
    }

    private static MenuItem CreateMenu(string header, Action action)
    {
        var item = new MenuItem { Header = header };
        item.Click += (_, _) => action();
        return item;
    }

    private void ResizeRight_DragDelta(object sender, DragDeltaEventArgs e) =>
        ResizeFromEdges(right: e.HorizontalChange);

    private void ResizeLeft_DragDelta(object sender, DragDeltaEventArgs e) =>
        ResizeFromEdges(left: e.HorizontalChange);

    private void ResizeBottom_DragDelta(object sender, DragDeltaEventArgs e) =>
        ResizeFromEdges(bottom: e.VerticalChange);

    private void ResizeTop_DragDelta(object sender, DragDeltaEventArgs e) =>
        ResizeFromEdges(top: e.VerticalChange);

    private void ResizeTopLeft_DragDelta(object sender, DragDeltaEventArgs e) =>
        ResizeFromEdges(left: e.HorizontalChange, top: e.VerticalChange);

    private void ResizeTopRight_DragDelta(object sender, DragDeltaEventArgs e) =>
        ResizeFromEdges(right: e.HorizontalChange, top: e.VerticalChange);

    private void ResizeBottomLeft_DragDelta(object sender, DragDeltaEventArgs e) =>
        ResizeFromEdges(left: e.HorizontalChange, bottom: e.VerticalChange);

    private void ResizeBottomRight_DragDelta(object sender, DragDeltaEventArgs e) =>
        ResizeFromEdges(right: e.HorizontalChange, bottom: e.VerticalChange);

    private void ResizeFromEdges(double left = 0, double top = 0, double right = 0, double bottom = 0)
    {
        if (Definition.IsLocked || Definition.IsRolledUp) return;

        var newLeft = Left;
        var newTop = Top;
        var newWidth = Width;
        var newHeight = Height;

        if (Math.Abs(right) > 0.01)
        {
            newWidth = Math.Max(MinWidth, Width + right);
        }

        if (Math.Abs(bottom) > 0.01)
        {
            newHeight = Math.Max(MinHeight, Height + bottom);
        }

        if (Math.Abs(left) > 0.01)
        {
            var proposedWidth = Width - left;
            if (proposedWidth >= MinWidth)
            {
                newLeft = Left + left;
                newWidth = proposedWidth;
            }
        }

        if (Math.Abs(top) > 0.01)
        {
            var proposedHeight = Height - top;
            if (proposedHeight >= MinHeight)
            {
                newTop = Top + top;
                newHeight = proposedHeight;
            }
        }

        Left = newLeft;
        Top = newTop;
        Width = newWidth;
        Height = newHeight;
        PersistGeometry();
    }

    private void Content_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) || e.Data.GetDataPresent(typeof(DesktopItemViewModel))
            ? DragDropEffects.Move
            : DragDropEffects.None;
        e.Handled = true;
    }

    private void Content_Drop(object sender, DragEventArgs e)
    {
        var tab = Definition.GetActiveTab();
        if (tab is null) return;

        string? sourceFenceId = e.Data.GetDataPresent("AstrixFenceId")
            ? e.Data.GetData("AstrixFenceId") as string
            : null;

        if (e.Data.GetDataPresent("AstrixItemPath") && e.Data.GetData("AstrixItemPath") is string transferPath)
        {
            if (!string.Equals(sourceFenceId, Definition.Id, StringComparison.OrdinalIgnoreCase))
            {
                ItemTransferRequested?.Invoke(this, transferPath, sourceFenceId);
                return;
            }
        }

        if (e.Data.GetDataPresent(DataFormats.FileDrop) && e.Data.GetData(DataFormats.FileDrop) is string[] files)
        {
            foreach (var file in files)
            {
                if (!string.IsNullOrWhiteSpace(sourceFenceId) &&
                    !string.Equals(sourceFenceId, Definition.Id, StringComparison.OrdinalIgnoreCase) &&
                    string.IsNullOrWhiteSpace(Definition.PortalPath))
                {
                    ItemTransferRequested?.Invoke(this, file, sourceFenceId);
                    continue;
                }

                if (!string.IsNullOrWhiteSpace(Definition.PortalPath) && Directory.Exists(Definition.PortalPath))
                {
                    try
                    {
                        DesktopFolderService.MoveOrCopyInto(file, Definition.PortalPath, copy: Keyboard.Modifiers.HasFlag(ModifierKeys.Control));
                    }
                    catch { /* ignore */ }
                }
                else if (!tab.ItemPaths.Contains(file, StringComparer.OrdinalIgnoreCase))
                {
                    tab.ItemPaths.Add(file);
                }
            }

            ReloadItems();
            Changed?.Invoke(this);
        }
    }

    private void Item_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: DesktopItemViewModel item })
        {
            _dragItem = item;
            _dragStart = e.GetPosition(this);
            if (e.ClickCount == 2)
            {
                DesktopFolderService.OpenItem(item.Path);
                _dragItem = null;
            }
        }
    }

    private void Item_MouseMove(object sender, MouseEventArgs e)
    {
        if (_dragItem is null || e.LeftButton != MouseButtonState.Pressed) return;
        var pos = e.GetPosition(this);
        if (Math.Abs(pos.X - _dragStart.X) < 6 && Math.Abs(pos.Y - _dragStart.Y) < 6) return;

        var data = new DataObject();
        data.SetData(typeof(DesktopItemViewModel), _dragItem);
        data.SetData(DataFormats.FileDrop, new[] { _dragItem.Path });
        data.SetData("AstrixFenceId", Definition.Id);
        data.SetData("AstrixItemPath", _dragItem.Path);
        DragDrop.DoDragDrop(this, data, DragDropEffects.Move | DragDropEffects.Copy);
        _dragItem = null;
    }

    private void Item_MouseLeftButtonUp(object sender, MouseButtonEventArgs e) => _dragItem = null;

    private void Item_MouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: DesktopItemViewModel item }) return;
        var menu = new ContextMenu();
        menu.Items.Add(CreateMenu("Ouvrir", () => DesktopFolderService.OpenItem(item.Path)));
        menu.Items.Add(CreateMenu("Renommer", () => RenameItem(item)));
        menu.Items.Add(CreateMenu("Supprimer", () => DeleteItem(item)));
        menu.Items.Add(CreateMenu("Retirer de la case", () => RemoveFromFence(item)));
        menu.IsOpen = true;
    }

    private void RenameItem(DesktopItemViewModel item)
    {
        var name = InputDialog.Prompt("ASTRIX — Renommer", "Nouveau nom :", item.DisplayName);
        if (string.IsNullOrWhiteSpace(name)) return;
        if (DesktopFolderService.TryRename(item.Path, name, out var newPath, out _) && newPath is not null)
        {
            ReplacePath(item.Path, newPath);
            ReloadItems();
            Changed?.Invoke(this);
        }
    }

    private void DeleteItem(DesktopItemViewModel item)
    {
        if (!DesktopFolderService.TryDeleteToRecycleBin(item.Path, out _)) return;
        RemoveFromFence(item);
    }

    private void RemoveFromFence(DesktopItemViewModel item)
    {
        foreach (var tab in Definition.Tabs)
        {
            tab.ItemPaths.RemoveAll(p => string.Equals(p, item.Path, StringComparison.OrdinalIgnoreCase));
        }

        ReloadItems();
        Changed?.Invoke(this);
    }

    private void ReplacePath(string oldPath, string newPath)
    {
        foreach (var tab in Definition.Tabs)
        {
            for (var i = 0; i < tab.ItemPaths.Count; i++)
            {
                if (string.Equals(tab.ItemPaths[i], oldPath, StringComparison.OrdinalIgnoreCase))
                {
                    tab.ItemPaths[i] = newPath;
                }
            }
        }
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.F2 && ItemsHost.Items.CurrentItem is DesktopItemViewModel rename)
        {
            RenameItem(rename);
            e.Handled = true;
        }
        else if (e.Key == Key.Delete && ItemsHost.Items.CurrentItem is DesktopItemViewModel del)
        {
            DeleteItem(del);
            e.Handled = true;
        }
    }

    private void Window_MouseEnter(object sender, MouseEventArgs e)
    {
        ApplyGhostState(hovered: true);
        if (!Definition.IsLocked && !Definition.IsRolledUp)
        {
            CropFrame.Opacity = 1;
        }
    }

    private void Window_MouseLeave(object sender, MouseEventArgs e)
    {
        ApplyGhostState(hovered: false);
        CropFrame.Opacity = 0;
    }

    private void ApplyGhostState(bool hovered = false, bool force = false)
    {
        if (!Definition.GhostMode)
        {
            Opacity = Definition.Opacity;
            _ghostDimmed = false;
            return;
        }

        var target = hovered ? Definition.Opacity : Math.Max(0.12, Definition.Opacity * 0.18);
        if (!force && Math.Abs(Opacity - target) < 0.01) return;
        Opacity = target;
        _ghostDimmed = !hovered;
    }

    public void AssignItem(string path)
    {
        var tab = Definition.GetActiveTab();
        if (tab is null) return;
        if (!tab.ItemPaths.Contains(path, StringComparer.OrdinalIgnoreCase))
        {
            tab.ItemPaths.Add(path);
            ReloadItems();
            Changed?.Invoke(this);
        }
    }
}
