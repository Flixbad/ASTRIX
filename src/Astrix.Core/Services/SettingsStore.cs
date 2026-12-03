using System.Text.Json;
using System.Text.Json.Serialization;
using Astrix.Core.Models;

namespace Astrix.Core.Services;

public sealed class SettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    private readonly string _filePath;
    private readonly object _sync = new();

    public SettingsStore(string? rootDirectory = null)
    {
        var root = rootDirectory ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "ASTRIX");
        Directory.CreateDirectory(root);
        _filePath = Path.Combine(root, "settings.json");
    }

    public string FilePath => _filePath;

    public AppSettings Load()
    {
        lock (_sync)
        {
            if (!File.Exists(_filePath))
            {
                var defaults = SettingsMigrator.EnsureLatest(AppSettings.CreateDefault());
                Save(defaults);
                return defaults;
            }

            try
            {
                var json = File.ReadAllText(_filePath);
                var settings = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ?? AppSettings.CreateDefault();
                foreach (var fence in settings.Fences)
                {
                    fence.EnsureDefaults();
                }

                SettingsMigrator.EnsureLatest(settings);
                Save(settings);
                return settings;
            }
            catch
            {
                var backup = _filePath + ".corrupt-" + DateTime.Now.ToString("yyyyMMddHHmmss");
                try { File.Copy(_filePath, backup, overwrite: true); } catch { /* ignore */ }
                var defaults = SettingsMigrator.EnsureLatest(AppSettings.CreateDefault());
                Save(defaults);
                return defaults;
            }
        }
    }

    public void Save(AppSettings settings)
    {
        lock (_sync)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_filePath)!);
            var json = JsonSerializer.Serialize(settings, JsonOptions);
            var temp = _filePath + ".tmp";
            File.WriteAllText(temp, json);
            File.Copy(temp, _filePath, overwrite: true);
            File.Delete(temp);
        }
    }

    public string Export(AppSettings settings)
    {
        // Never leak a GitHub PAT in exported configs.
        var cloneJson = JsonSerializer.Serialize(settings, JsonOptions);
        var clone = JsonSerializer.Deserialize<AppSettings>(cloneJson, JsonOptions) ?? settings;
        clone.Updates ??= new UpdateSettings();
        clone.Updates.GitHubToken = null;
        return JsonSerializer.Serialize(clone, JsonOptions);
    }

    public AppSettings? Import(string json)
    {
        try
        {
            var settings = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
            settings?.Fences.ForEach(f => f.EnsureDefaults());
            return settings;
        }
        catch
        {
            return null;
        }
    }
}
