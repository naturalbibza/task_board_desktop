using CommunityToolkit.Mvvm.ComponentModel;
using TaskBoard.Desktop.Navigation;

namespace TaskBoard.Desktop.ViewModels;

/// <summary>Оболочка окна: хранит текущий экран и подписывается на навигацию.</summary>
public sealed partial class ShellViewModel : ObservableObject
{
    private readonly INavigationService _navigation;

    [ObservableProperty]
    private object? currentViewModel;

    public ShellViewModel(INavigationService navigation, WelcomeViewModel welcome)
    {
        _navigation = navigation;
        _navigation.CurrentChanged += OnCurrentChanged;
        _navigation.Navigate(welcome);
        CurrentViewModel = _navigation.CurrentViewModel;
    }

    private void OnCurrentChanged(object? sender, EventArgs e)
    {
        CurrentViewModel = _navigation.CurrentViewModel;
    }
}
