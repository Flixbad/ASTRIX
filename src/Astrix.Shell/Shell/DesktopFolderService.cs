using System.Diagnostics;
using System.IO;
using Astrix.Core.Services;

namespace Astrix.Shell.Shell;

public sealed class DesktopItem
{
    public required string Path { get; init; }
    public required string Name { get; init; }
    public bool IsDirectory { get; init; }
    public DateTime LastWriteUtc { get; init; }
}

public static class DesktopFolderService
{
    public static string GetUserDesktopPath() =>
        Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);

    public static string GetPublicDesktopPath() =>
        Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory);

    public static string GetDownloadsPath()
    {
        var downloads = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            "Downloads");
        return Directory.Exists(downloads)
            ? downloads
            : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
    }

    public static IReadOnlyList<DesktopItem> ListFolder(string folderPath, string? filterPatterns = null)
    {
        if (!Directory.Exists(folderPath))
        {
            return [];
        }

        var items = new List<DesktopItem>();
        try
        {
            foreach (var dir in Directory.EnumerateDirectories(folderPath))
            {
                if (ShouldSkip(dir)) continue;
                if (filterPatterns is not null && !PatternMatcher.Matches(dir, filterPatterns)) continue;
                var info = new DirectoryInfo(dir);
                items.Add(new DesktopItem
                {
                    Path = dir,
                    Name = info.Name,
                    IsDirectory = true,
                    LastWriteUtc = info.LastWriteTimeUtc
                });
            }

            foreach (var file in Directory.EnumerateFiles(folderPath))
            {
                if (ShouldSkip(file)) continue;
                if (filterPatterns is not null && !PatternMatcher.Matches(file, filterPatterns)) continue;
                var info = new FileInfo(file);
                items.Add(new DesktopItem
                {
                    Path = file,
                    Name = Path.GetFileNameWithoutExtension(file),
                    IsDirectory = false,
                    LastWriteUtc = info.LastWriteTimeUtc
                });
            }
        }
        catch
        {
            return items;
        }

        return items
            .OrderByDescending(i => i.IsDirectory)
            .ThenBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    public static IReadOnlyList<string> ListDesktopPaths()
    {
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var root in new[] { GetUserDesktopPath(), GetPublicDesktopPath() })
        {
            foreach (var item in ListFolder(root))
            {
                paths.Add(item.Path);
            }
        }

        return paths.ToList();
    }

    public static void OpenItem(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return;
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = path,
                UseShellExecute = true
            });
        }
        catch
        {
            // ignore open failures
        }
    }

    public static bool TryRename(string path, string newName, out string? newPath, out string? error)
    {
        newPath = null;
        error = null;
        try
        {
            if (string.IsNullOrWhiteSpace(newName))
            {
                error = "Nom invalide.";
                return false;
            }

            var dir = Path.GetDirectoryName(path)!;
            var ext = Path.GetExtension(path);
            var target = Path.Combine(dir, newName + (Directory.Exists(path) ? string.Empty : ext));
            if (File.Exists(target) || Directory.Exists(target))
            {
                error = "Un élément porte déjà ce nom.";
                return false;
            }

            if (Directory.Exists(path)) Directory.Move(path, target);
            else File.Move(path, target);
            newPath = target;
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    public static bool TryDeleteToRecycleBin(string path, out string? error) =>
        RecycleBinService.SendToRecycleBin(path, out error);

    public static string MoveOrCopyInto(string sourcePath, string destinationFolder, bool copy)
    {
        Directory.CreateDirectory(destinationFolder);
        var name = Path.GetFileName(sourcePath);
        var dest = Path.Combine(destinationFolder, name);
        dest = EnsureUniquePath(dest);

        if (Directory.Exists(sourcePath))
        {
            if (copy) CopyDirectory(sourcePath, dest);
            else Directory.Move(sourcePath, dest);
        }
        else
        {
            if (copy) File.Copy(sourcePath, dest);
            else File.Move(sourcePath, dest);
        }

        return dest;
    }

    private static string EnsureUniquePath(string path)
    {
        if (!File.Exists(path) && !Directory.Exists(path)) return path;
        var dir = Path.GetDirectoryName(path)!;
        var name = Path.GetFileNameWithoutExtension(path);
        var ext = Path.GetExtension(path);
        for (var i = 2; i < 1000; i++)
        {
            var candidate = Path.Combine(dir, $"{name} ({i}){ext}");
            if (!File.Exists(candidate) && !Directory.Exists(candidate))
            {
                return candidate;
            }
        }

        return path;
    }

    private static void CopyDirectory(string source, string dest)
    {
        Directory.CreateDirectory(dest);
        foreach (var file in Directory.GetFiles(source))
        {
            File.Copy(file, Path.Combine(dest, Path.GetFileName(file)), overwrite: false);
        }

        foreach (var dir in Directory.GetDirectories(source))
        {
            CopyDirectory(dir, Path.Combine(dest, Path.GetFileName(dir)));
        }
    }

    private static bool ShouldSkip(string path)
    {
        var name = Path.GetFileName(path);
        return name.StartsWith('.') || name.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase);
    }
}
