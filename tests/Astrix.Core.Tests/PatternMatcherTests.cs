using Astrix.Core.Services;

namespace Astrix.Core.Tests;

public class PatternMatcherTests
{
    [Theory]
    [InlineData("game.exe", "*.exe", false, true)]
    [InlineData("photo.PNG", "*.png;*.jpg", false, true)]
    [InlineData("notes.txt", "*.png;*.jpg", false, false)]
    [InlineData("temp.tmp", "*.*;!*.tmp", false, false)]
    [InlineData("report.docx", "*.doc*;*.pdf", false, true)]
    [InlineData("Mon Dossier", "<folder>", true, true)]
    [InlineData("archive.zip", "<folder>", false, false)]
    [InlineData("Mon Dossier", "*.zip;*.rar", true, false)]
    public void Matches_Expected(string file, string pattern, bool isDir, bool expected)
    {
        Assert.Equal(expected, PatternMatcher.Matches(file, pattern, isDir));
    }
}
