using TaskBoard.Core.Settings;
using TaskBoard.Desktop.Navigation;
using TaskBoard.Desktop.ViewModels;

namespace TaskBoard.Desktop.Tests;

public sealed class NavigationServiceTests
{
    [Fact]
    public void Navigate_UpdatesCurrentAndRaisesEvent()
    {
        var navigation = new NavigationService();
        var welcome = new WelcomeViewModel(new AppSettings());
        var raised = 0;
        navigation.CurrentChanged += (_, _) => raised += 1;

        navigation.Navigate(welcome);

        Assert.Same(welcome, navigation.CurrentViewModel);
        Assert.Equal(1, raised);
    }

    [Fact]
    public void Navigate_Null_Throws()
    {
        var navigation = new NavigationService();

        Assert.Throws<ArgumentNullException>(() => navigation.Navigate(null!));
    }
}
