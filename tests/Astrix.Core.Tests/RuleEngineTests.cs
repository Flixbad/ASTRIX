using Astrix.Core.Models;
using Astrix.Core.Services;

namespace Astrix.Core.Tests;

public class RuleEngineTests
{
    [Fact]
    public void ApplyRules_AssignsItemsToTargetFence()
    {
        var settings = AppSettings.CreateDefault();
        var appsFence = settings.Fences.First(f => f.Title == "Applications");
        var engine = new RuleEngine();

        var desktop = Path.Combine(Path.GetTempPath(), "astrix-desktop-test");
        Directory.CreateDirectory(desktop);
        var exe = Path.Combine(desktop, "DemoApp.exe");
        var png = Path.Combine(desktop, "Shot.png");
        File.WriteAllText(exe, "x");
        File.WriteAllText(png, "x");

        try
        {
            var count = engine.ApplyRules(settings, [exe, png]);
            Assert.True(count >= 2);
            Assert.Contains(exe, appsFence.Tabs[0].ItemPaths, StringComparer.OrdinalIgnoreCase);
            var media = settings.Fences.First(f => f.Title == "Médias");
            Assert.Contains(png, media.Tabs[0].ItemPaths, StringComparer.OrdinalIgnoreCase);
        }
        finally
        {
            File.Delete(exe);
            File.Delete(png);
            Directory.Delete(desktop, recursive: true);
        }
    }
}
