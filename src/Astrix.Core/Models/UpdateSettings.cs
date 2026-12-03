namespace Astrix.Core.Models;

public sealed class UpdateSettings
{
    public bool CheckOnStartup { get; set; } = true;
    public string GitHubOwner { get; set; } = "Flixbad";
    public string GitHubRepo { get; set; } = "ASTRIX";
    /// <summary>Optional classic PAT (repo scope) for private GitHub releases. Not exported.</summary>
    public string? GitHubToken { get; set; }
}
