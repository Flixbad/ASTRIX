using Astrix.Core.Models;
using Astrix.Core.Services;

namespace Astrix.Core.Tests;

public class SettingsStoreTests
{
    [Fact]
    public void SaveAndLoad_RoundTrips()
    {
        var dir = Path.Combine(Path.GetTempPath(), "astrix-settings-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var store = new SettingsStore(dir);
            var settings = AppSettings.CreateDefault();
            settings.StartWithWindows = false;
            settings.Fences[0].Title = "Jeux";
            store.Save(settings);

            var loaded = store.Load();
            Assert.False(loaded.StartWithWindows);
            Assert.Equal("Jeux", loaded.Fences[0].Title);
            Assert.NotEmpty(loaded.Rules);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }
}
