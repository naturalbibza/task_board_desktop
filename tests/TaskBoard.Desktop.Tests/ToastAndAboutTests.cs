using System.IO;
using TaskBoard.Core.Settings;
using TaskBoard.Desktop.Services;

namespace TaskBoard.Desktop.Tests;

public sealed class ToastAndAboutTests
{
    [Fact]
    public void Toasts_IgnoreEmptyAndCapVisibleItems()
    {
        var toasts = new ToastService();

        toasts.Show("   ");
        Assert.Empty(toasts.Items);

        for (var i = 0; i < 6; i += 1)
        {
            toasts.Show($"Сообщение {i}");
        }

        Assert.Equal(4, toasts.Items.Count);
        Assert.Equal("Сообщение 2", toasts.Items[0].Message);

        toasts.Dismiss(toasts.Items[0]);
        Assert.Equal(3, toasts.Items.Count);
    }

    [Fact]
    public void Toast_GlyphDependsOnKind()
    {
        Assert.Equal("✓", new ToastItem("ok", ToastKind.Success, DateTimeOffset.UtcNow).Glyph);
        Assert.Equal("!", new ToastItem("err", ToastKind.Error, DateTimeOffset.UtcNow).Glyph);
        Assert.Equal("i", new ToastItem("info", ToastKind.Info, DateTimeOffset.UtcNow).Glyph);
    }

    [Fact]
    public void About_OpenAndClose()
    {
        var directory = Path.Combine(Path.GetTempPath(), "taskboard-about", Guid.NewGuid().ToString("N"));
        var path = Path.Combine(directory, "settings.json");
        try
        {
            var theme = new ThemeService(new UiPreferencesStore(path));
            var about = new AboutViewModel(theme, new AppSettings());

            Assert.False(about.IsOpen);
            about.Open();
            Assert.True(about.IsOpen);

            about.CloseCommand.Execute(null);
            Assert.False(about.IsOpen);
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
