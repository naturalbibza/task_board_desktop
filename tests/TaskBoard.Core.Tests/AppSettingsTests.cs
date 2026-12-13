using TaskBoard.Core.Settings;

namespace TaskBoard.Core.Tests;

public sealed class AppSettingsTests
{
    [Fact]
    public void DefaultServerUrl_IsProduction()
    {
        Assert.Equal("https://bibza.ru", new AppSettings().ServerUrl);
    }

    [Fact]
    public void AppPaths_AreInsideLocalAppData()
    {
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

        Assert.StartsWith(localAppData, AppPaths.RootDirectory, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("TaskBoard", AppPaths.RootDirectory, StringComparison.Ordinal);
        Assert.EndsWith("session.dat", AppPaths.SessionFile, StringComparison.Ordinal);
    }

    [Fact]
    public void ApiVersion_IsTwo()
    {
        Assert.Equal("2.0", AppInfo.ApiVersion);
    }
}
