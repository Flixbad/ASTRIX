using System.IO;
using Astrix.Shell.Shell;

namespace Astrix.Shell.Desktop;

/// <summary>
/// Watches the user + public Desktop folders and raises coalesced change events.
/// </summary>
public sealed class DesktopWatcher : IDisposable
{
    private readonly List<FileSystemWatcher> _watchers = [];
    private readonly System.Timers.Timer _debounce;
    private readonly HashSet<string> _pending = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _sync = new();
    private bool _disposed;

    public event Action<IReadOnlyList<string>>? ItemsChanged;

    public DesktopWatcher()
    {
        _debounce = new System.Timers.Timer(500) { AutoReset = false };
        _debounce.Elapsed += (_, _) => Flush();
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
            watcher.Created += OnEvent;
            watcher.Changed += OnEvent;
            watcher.Renamed += OnRenamed;
            watcher.Deleted += OnDeleted;
            _watchers.Add(watcher);
        }
    }

    public void Stop()
    {
        foreach (var watcher in _watchers)
        {
            watcher.EnableRaisingEvents = false;
            watcher.Dispose();
        }

        _watchers.Clear();
        lock (_sync) _pending.Clear();
    }

    private void OnEvent(object sender, FileSystemEventArgs e) => Queue(e.FullPath);

    private void OnRenamed(object sender, RenamedEventArgs e)
    {
        Queue(e.OldFullPath);
        Queue(e.FullPath);
    }

    private void OnDeleted(object sender, FileSystemEventArgs e) => Queue(e.FullPath);

    private void Queue(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return;
        var name = Path.GetFileName(path);
        if (name.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase) || name.StartsWith('.')) return;

        lock (_sync)
        {
            _pending.Add(path);
            _debounce.Stop();
            _debounce.Start();
        }
    }

    private void Flush()
    {
        List<string> batch;
        lock (_sync)
        {
            batch = _pending.ToList();
            _pending.Clear();
        }

        if (batch.Count > 0)
        {
            ItemsChanged?.Invoke(batch);
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Stop();
        _debounce.Dispose();
    }
}
