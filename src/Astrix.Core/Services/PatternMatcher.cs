using System.Text.RegularExpressions;

namespace Astrix.Core.Services;

public static class PatternMatcher
{
    public static bool Matches(string fileName, string patterns)
    {
        if (string.IsNullOrWhiteSpace(patterns) || patterns.Trim() == "*.*")
        {
            return true;
        }

        var name = Path.GetFileName(fileName);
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

            var isMatch = GlobMatch(name, pattern);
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

    public static bool GlobMatch(string input, string pattern)
    {
        var regex = "^" + Regex.Escape(pattern)
            .Replace("\\*", ".*", StringComparison.Ordinal)
            .Replace("\\?", ".", StringComparison.Ordinal) + "$";
        return Regex.IsMatch(input, regex, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }
}
