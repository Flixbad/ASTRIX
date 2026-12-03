using System.IO;
using System.Text.RegularExpressions;
using Astrix.Shell.Shell;

namespace Astrix.Shell.Desktop;

/// <summary>
/// Watches Desktop folders. New items stay pending until Explorer rename finishes
/// (Enter / click away), then raise <see cref="ItemsChanged"/>.
/// </summary>
public sealed class DesktopWatcher : IDisposable
{
    private static readonly Regex DefaultNewName = new(
        @"^(Nouveau dossier|New folder|Nouveau document texte|New Text Document|Nouveau bitmap|Nouveau fichier RTF|New Bitmap Image|New Compressed \(zipped\) Folder)(\s*\(\d+\))?$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private readonly List<FileSystemWatcher> _watchers = [];
    private readonly Dictionary<string, PendingItem> _pending = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _sync = new();
    private readonly System.Timers.Timer _tick;
    private bool _disposed;

    public event Action<IReadOnlyList<string>>? ItemsChanged;

    public DesktopWatcher()
    {
        _tick = new System.Timers.Timer(250) { AutoReset = true };
        _tick.Elapsed += (_, _) => Pulse();
    }

    public void Start()
    {
        Stop();
        foreach (var root in new[]
                 {
                     DesktopFolderService.GetUserDesktopPath(),
                     DesktopFolderService.GetPublicDesktopPath()
                 }.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (!Directory.Exists(root)) continue;
            var watcher = new FileSystemWatcher(root)
            {
                IncludeSubdirectories = false,
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite | NotifyFilters.Size,
                EnableRaisingEvents = true
            };
            watcher.Created += OnCreated;
            watcher.Changed += OnChanged;
            watcher.Renamed += OnRenamed;
            watcher.Deleted += OnDeleted;
            _watchers.Add(watcher);
        }

        _tick.Start();
    }

    public void Stop()
    {
        _tick.Stop();
        foreach (var watcher in _watchers)
        {
            watcher.EnableRaisingEvents = false;
            watcher.Dispose();
        }

        _watchers.Clear();
        lock (_sync) _pending.Clear();
    }

    private void OnCreated(object sender, FileSystemEventArgs e)
    {
        if (ShouldSkip(e.FullPath)) return;

        var name = Path.GetFileName(e.FullPath);
        var isDir = Directory.Exists(e.FullPath);
        var waitForRename = isDir || IsDefaultNewName(name);

        lock (_sync)
        {
            _pending[e.FullPath] = new PendingItem
            {
                Path = e.FullPath,
                CreatedUtc = DateTime.UtcNow,
                LastEventUtc = DateTime.UtcNow,
                WaitingForRename = waitForRename,
                SawRename = false
            };
        }
    }

    private void OnChanged(object sender, FileSystemEventArgs e)
    {
        if (ShouldSkip(e.FullPath)) return;
        lock (_sync)
        {
            if (_pending.TryGetValue(e.FullPath, out var item))
            {
                item.LastEventUtc = DateTime.UtcNow;
            }
        }
    }

    private void OnRenamed(object sender, RenamedEventArgs e)
    {
        if (ShouldSkip(e.FullPath) && ShouldSkip(e.OldFullPath)) return;

        lock (_sync)
        {
            // Old temp name is gone — drop it and track the final name.
            _pending.Remove(e.OldFullPath);

            _pending[e.FullPath] = new PendingItem
            {
                Path = e.FullPath,
                CreatedUtc = DateTime.UtcNow,
                LastEventUtc = DateTime.UtcNow,
                WaitingForRename = false,
                SawRename = true
            };
        }

        // Notify only the old path for cleanup; the new path waits a short quiet period.
        if (!ShouldSkip(e.OldFullPath))
        {
            ItemsChanged?.Invoke([e.OldFullPath]);
        }
    }

    private void OnDeleted(object sender, FileSystemEventArgs e)
    {
        if (ShouldSkip(e.FullPath)) return;
        lock (_sync)
        {
            _pending.Remove(e.FullPath);
        }

        ItemsChanged?.Invoke([e.FullPath]);
    }

    private void Pulse()
    {
        List<string> ready;
        lock (_sync)
        {
            var now = DateTime.UtcNow;
            ready = [];

            foreach (var item in _pending.Values.ToList())
            {
                if (!File.Exists(item.Path) && !Directory.Exists(item.Path))
                {
                    _pending.Remove(item.Path);
                    continue;
                }

                var quietMs = (now - item.LastEventUtc).TotalMilliseconds;
                var ageMs = (now - item.CreatedUtc).TotalMilliseconds;

                // Still in Explorer "name me" flow (Nouveau dossier, etc.): wait for rename.
                if (item.WaitingForRename && !item.SawRename)
                {
                    var currentName = Path.GetFileName(item.Path);
                    if (IsDefaultNewName(currentName))
                    {
                        // User kept the default name and validated — give ~2.2s quiet after create events settle,
                        // or give up waiting after 15s and take it as-is.
                        if (quietMs < 2200 && ageMs < 15000)
                        {
                            continue;
                        }
                    }
                    else
                    {
                        // Name already custom but we missed Renamed — treat as ready after short quiet.
                        if (quietMs < 600) continue;
                    }
                }
                else
                {
                    // After rename (or non-default create): short quiet period then commit.
                    if (quietMs < 500) continue;
                }

                ready.Add(item.Path);
                _pending.Remove(item.Path);
            }
        }

        if (ready.Count > 0)
        {
            ItemsChanged?.Invoke(ready);
        }
    }

    private static bool IsDefaultNewName(string name) => DefaultNewName.IsMatch(name.Trim());

    private static bool ShouldSkip(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return true;
        var name = Path.GetFileName(path);
        return name.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase) || name.StartsWith('.');
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Stop();
        _tick.Dispose();
    }

    private sealed class PendingItem
    {
        public required string Path { get; init; }
        public DateTime CreatedUtc { get; init; }
        public DateTime LastEventUtc { get; set; }
        public bool WaitingForRename { get; set; }
        public bool SawRename { get; set; }
    }
}
