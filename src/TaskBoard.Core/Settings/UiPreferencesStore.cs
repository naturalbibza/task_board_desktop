using System.Text.Json;

namespace TaskBoard.Core.Settings;

/// <summary>
/// Читает и сохраняет <see cref="UiPreferences"/> в settings.json. Битый файл не мешает
/// запуску — настройки просто начинаются с значений по умолчанию.
/// </summary>
public sealed class UiPreferencesStore
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
    };

    private readonly string _filePath;
    private readonly object _gate = new();
    private UiPreferences _current;

    public UiPreferencesStore(string? filePath = null)
    {
        _filePath = filePath ?? AppPaths.SettingsFile;
        _current = Load();
    }

    public UiPreferences Current => _current;

    public void Save()
    {
        lock (_gate)
        {
            var directory = Path.GetDirectoryName(_filePath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var tempPath = _filePath + ".tmp";
            File.WriteAllBytes(tempPath, JsonSerializer.SerializeToUtf8Bytes(_current, JsonOptions));
            try
            {
                File.Move(tempPath, _filePath, overwrite: true);
            }
            finally
            {
                if (File.Exists(tempPath))
                {
                    File.Delete(tempPath);
                }
            }
        }
    }

    private UiPreferences Load()
    {
        if (!File.Exists(_filePath))
        {
            return new UiPreferences();
        }

        try
        {
            var bytes = File.ReadAllBytes(_filePath);
            var json = bytes.AsSpan();
            if (json.Length >= 3 && json[0] == 0xEF && json[1] == 0xBB && json[2] == 0xBF)
            {
                json = json[3..];
            }

            var preferences = JsonSerializer.Deserialize<UiPreferences>(json, JsonOptions)
                ?? new UiPreferences();
            preferences.Theme = ThemeModes.Normalize(preferences.Theme);
            return preferences;
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            return new UiPreferences();
        }
    }
}
