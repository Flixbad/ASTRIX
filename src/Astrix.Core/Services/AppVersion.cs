using System.Reflection;

namespace Astrix.Core.Services;

public static class AppVersion
{
    public static string Current
    {
        get
        {
            var version = Assembly.GetEntryAssembly()?.GetName().Version
                          ?? Assembly.GetExecutingAssembly().GetName().Version;
            if (version is null) return "1.0.0";
            return $"{version.Major}.{version.Minor}.{version.Build}";
        }
    }

    public static Version Parse(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return new Version(0, 0, 0);

        var cleaned = raw.Trim();
        if (cleaned.StartsWith("v", StringComparison.OrdinalIgnoreCase))
            cleaned = cleaned[1..];

        // Tags like 1.1.0-beta → 1.1.0
        var dash = cleaned.IndexOf('-');
        if (dash > 0) cleaned = cleaned[..dash];

        return Version.TryParse(cleaned, out var version)
            ? version
            : new Version(0, 0, 0);
    }

    public static bool IsNewer(string candidate, string current)
        => Parse(candidate) > Parse(current);
}
