using Astrix.Core.Services;

namespace Astrix.Core.Tests;

public class PatternMatcherTests
{
    [Theory]
    [InlineData("game.exe", "*.exe", true)]
    [InlineData("photo.PNG", "*.png;*.jpg", true)]
    [InlineData("notes.txt", "*.png;*.jpg", false)]
    [InlineData("temp.tmp", "*.*;!*.tmp", false)]
    [InlineData("report.docx", "*.doc*;*.pdf", true)]
    public void Matches_Expected(string file, string pattern, bool expected)
    {
        Assert.Equal(expected, PatternMatcher.Matches(file, pattern));
    }
}
