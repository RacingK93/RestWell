using System.IO;
using System.Text.Json;
using RestWell.Models;

namespace RestWell.Services;

public sealed class SettingsStore
{
    public static string DataDirectory => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RestWell");
    private readonly string _directory;
    private readonly string _path;

    public SettingsStore(string? directory = null)
    {
        _directory = directory ?? DataDirectory;
        _path = Path.Combine(_directory, "settings.json");
    }

    public UserSettings Load()
    {
        try
        {
            if (!File.Exists(_path)) return new();
            var settings = JsonSerializer.Deserialize<UserSettings>(File.ReadAllText(_path));
            return settings is not null && settings.IsValid() ? settings : new();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return new();
        }
    }

    public bool Save(UserSettings settings)
    {
        if (!settings.IsValid()) return false;
        try
        {
            Directory.CreateDirectory(_directory);
            var temporary = _path + ".tmp";
            File.WriteAllText(temporary, JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(temporary, _path, true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
