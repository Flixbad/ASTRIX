using Astrix.Core.Models;
using Astrix.Core.Services;

namespace Astrix.Core.Tests;

public class RuleEngineTests
{
    [Fact]
    public void ApplyRules_AssignsFoldersAndFiles()
    {
        var settings = AppSettings.CreateDefault();
        SettingsMigrator.EnsureLatest(settings);
        var foldersFence = settings.Fences.First(f => f.Title == "Dossiers");
        var appsFence = settings.Fences.First(f => f.Title == "Applications");
        var media = settings.Fences.First(f => f.Title == "Médias");
        var engine = new RuleEngine();

        var desktop = Path.Combine(Path.GetTempPath(), "astrix-desktop-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(desktop);
        var folder = Path.Combine(desktop, "Projets");
        Directory.CreateDirectory(folder);
        var exe = Path.Combine(desktop, "DemoApp.exe");
        var png = Path.Combine(desktop, "Shot.png");
        File.WriteAllText(exe, "x");
        File.WriteAllText(png, "x");

        try
        {
            var count = engine.ApplyRules(settings, [folder, exe, png]);
            Assert.True(count >= 3);
            Assert.Contains(folder, foldersFence.Tabs[0].ItemPaths, StringComparer.OrdinalIgnoreCase);
            Assert.Contains(exe, appsFence.Tabs[0].ItemPaths, StringComparer.OrdinalIgnoreCase);
            Assert.Contains(png, media.Tabs[0].ItemPaths, StringComparer.OrdinalIgnoreCase);
        }
        finally
        {
            Directory.Delete(desktop, recursive: true);
        }
    }

    [Fact]
    public void AssignNewItem_DoesNotWipeExisting()
    {
        var settings = AppSettings.CreateDefault();
        SettingsMigrator.EnsureLatest(settings);
        var engine = new RuleEngine();
        var desktop = Path.Combine(Path.GetTempPath(), "astrix-live-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(desktop);
        var first = Path.Combine(desktop, "OldFolder");
        var second = Path.Combine(desktop, "NewFolder");
        Directory.CreateDirectory(first);
        Directory.CreateDirectory(second);

        try
        {
            Assert.True(engine.AssignNewItem(settings, first));
            Assert.True(engine.AssignNewItem(settings, second));
            var folders = settings.Fences.First(f => f.Title == "Dossiers").Tabs[0].ItemPaths;
            Assert.Contains(first, folders, StringComparer.OrdinalIgnoreCase);
            Assert.Contains(second, folders, StringComparer.OrdinalIgnoreCase);
        }
        finally
        {
            Directory.Delete(desktop, recursive: true);
        }
    }
}
