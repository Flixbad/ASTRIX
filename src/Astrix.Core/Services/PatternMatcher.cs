using System.Text.RegularExpressions;

namespace Astrix.Core.Services;

public static class PatternMatcher
{
    public static bool Matches(string pathOrFileName, string patterns, bool? isDirectory = null)
    {
        if (string.IsNullOrWhiteSpace(patterns) || patterns.Trim() == "*.*")
        {
            return true;
        }

        var name = Path.GetFileName(pathOrFileName);
        var isDir = isDirectory ?? LooksLikeDirectory(pathOrFileName);
        var includeHit = false;
        var hasInclude = false;

        foreach (var raw in patterns.Split([';', '|'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var negate = raw.StartsWith('!');
            var pattern = negate ? raw[1..] : raw;
            if (string.IsNullOrWhiteSpace(pattern))
            {
                continue;
            }

            bool isMatch;
            if (IsFolderToken(pattern))
            {
                isMatch = isDir;
            }
            else if (isDir)
            {
                // Extension globs never match real folders.
                isMatch = false;
            }
            else
            {
                isMatch = GlobMatch(name, pattern);
            }

            if (negate)
            {
                if (isMatch)
                {
                    return false;
                }
            }
            else
            {
                hasInclude = true;
                if (isMatch)
                {
                    includeHit = true;
                }
            }
        }

        return !hasInclude || includeHit;
    }

    public static bool IsFolderToken(string pattern) =>
        pattern.Equals("<folder>", StringComparison.OrdinalIgnoreCase)
        || pattern.Equals("<dir>", StringComparison.OrdinalIgnoreCase)
        || pattern.Equals("<dossier>", StringComparison.OrdinalIgnoreCase)
        || pattern.Equals("<folders>", StringComparison.OrdinalIgnoreCase);

    public static bool GlobMatch(string input, string pattern)
    {
        var regex = "^" + Regex.Escape(pattern)
            .Replace("\\*", ".*", StringComparison.Ordinal)
            .Replace("\\?", ".", StringComparison.Ordinal) + "$";
        return Regex.IsMatch(input, regex, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }

    private static bool LooksLikeDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path)) return true;
            if (File.Exists(path)) return false;
            return string.IsNullOrEmpty(Path.GetExtension(path));
        }
        catch
        {
            return false;
        }
    }
}
