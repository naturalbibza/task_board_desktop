using CommunityToolkit.Mvvm.ComponentModel;
using TaskBoard.Desktop.Navigation;
using TaskBoard.Desktop.Services;

namespace TaskBoard.Desktop.ViewModels;

/// <summary>Оболочка окна: хранит текущий экран и подписывается на навигацию.</summary>
public sealed partial class ShellViewModel : ObservableObject
{
    private readonly INavigationService _navigation;

    [ObservableProperty]
    private object? currentViewModel;

    public ShellViewModel(
        INavigationService navigation,
        WelcomeViewModel welcome,
        AboutViewModel about,
        ToastService toasts)
    {
        _navigation = navigation;
        _navigation.CurrentChanged += OnCurrentChanged;
        _navigation.Navigate(welcome);
        CurrentViewModel = _navigation.CurrentViewModel;
        About = about;
        Toasts = toasts;
    }

    public AboutViewModel About { get; }

    public ToastService Toasts { get; }

    /// <summary>Esc: сначала «О программе», затем оверлеи текущего экрана.</summary>
    public bool HandleEscape()
    {
        if (About.IsOpen)
        {
            About.IsOpen = false;
            return true;
        }

        return CurrentViewModel is BoardViewModel board && board.TryCloseOverlay();
    }

    private void OnCurrentChanged(object? sender, EventArgs e)
    {
        CurrentViewModel = _navigation.CurrentViewModel;
    }
}
