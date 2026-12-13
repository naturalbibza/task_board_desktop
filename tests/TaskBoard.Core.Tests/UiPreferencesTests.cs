using TaskBoard.Core.Settings;

namespace TaskBoard.Core.Tests;

public sealed class UiPreferencesTests
{
    [Theory]
    [InlineData("Light", "Light")]
    [InlineData("Dark", "Dark")]
    [InlineData("dark", "System")]
    [InlineData("", "System")]
    [InlineData(null, "System")]
    [InlineData("Purple", "System")]
    public void Normalize_AcceptsOnlyKnownModes(string? value, string expected)
        => Assert.Equal(expected, ThemeModes.Normalize(value));

    [Fact]
    public void Store_RoundTripsThemeAndWindow()
    {
        var directory = Path.Combine(Path.GetTempPath(), "taskboard-ui", Guid.NewGuid().ToString("N"));
        var path = Path.Combine(directory, "settings.json");
        try
        {
            var store = new UiPreferencesStore(path);
            Assert.Equal(ThemeModes.System, store.Current.Theme);
            Assert.Null(store.Current.WindowWidth);

            store.Current.Theme = ThemeModes.Dark;
            store.Current.WindowWidth = 1280;
            store.Current.WindowHeight = 800;
            store.Current.WindowLeft = 40;
            store.Current.WindowTop = 30;
            store.Current.WindowMaximized = true;
            store.Save();

            var reloaded = new UiPreferencesStore(path);

            Assert.Equal(ThemeModes.Dark, reloaded.Current.Theme);
            Assert.Equal(1280, reloaded.Current.WindowWidth);
            Assert.Equal(800, reloaded.Current.WindowHeight);
            Assert.Equal(40, reloaded.Current.WindowLeft);
            Assert.Equal(30, reloaded.Current.WindowTop);
            Assert.True(reloaded.Current.WindowMaximized);
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    [Fact]
    public void Store_ReadsUtf8BomFromEditedFile()
    {
        var directory = Path.Combine(Path.GetTempPath(), "taskboard-ui", Guid.NewGuid().ToString("N"));
        var path = Path.Combine(directory, "settings.json");
        try
        {
            Directory.CreateDirectory(directory);
            var json = """{ "theme": "Dark", "windowWidth": 1200 }""";
            var bom = new byte[] { 0xEF, 0xBB, 0xBF };
            File.WriteAllBytes(path, [.. bom, .. System.Text.Encoding.UTF8.GetBytes(json)]);

            var store = new UiPreferencesStore(path);

            Assert.Equal(ThemeModes.Dark, store.Current.Theme);
            Assert.Equal(1200, store.Current.WindowWidth);
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    [Fact]
    public void Store_CorruptFile_FallsBackToDefaults()
    {
        var directory = Path.Combine(Path.GetTempPath(), "taskboard-ui", Guid.NewGuid().ToString("N"));
        var path = Path.Combine(directory, "settings.json");
        try
        {
            Directory.CreateDirectory(directory);
            File.WriteAllText(path, "{ not json");

            var store = new UiPreferencesStore(path);

            Assert.Equal(ThemeModes.System, store.Current.Theme);
            Assert.Null(store.Current.WindowWidth);
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }
}
