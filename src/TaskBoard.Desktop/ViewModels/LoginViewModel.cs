using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TaskBoard.Core.Models;
using TaskBoard.Core.Session;
using TaskBoard.Core.Settings;
using TaskBoard.Desktop.Navigation;
using TaskBoard.Desktop.Services;
using TaskBoard.Desktop.State;

namespace TaskBoard.Desktop.ViewModels;

public sealed partial class LoginViewModel : ObservableObject
{
    private readonly SessionService _session;
    private readonly CurrentUserState _currentUser;
    private readonly INavigationService _navigation;
    private readonly ViewModelFactory _factory;
    private readonly IAboutService _about;

    public LoginViewModel(
        SessionService session,
        CurrentUserState currentUser,
        INavigationService navigation,
        ViewModelFactory factory,
        IAboutService about,
        AppSettings settings)
    {
        _session = session;
        _currentUser = currentUser;
        _navigation = navigation;
        _factory = factory;
        _about = about;
        ServerUrl = settings.ServerUrl;
    }

    [ObservableProperty]
    private string email = string.Empty;

    [ObservableProperty]
    private string password = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string? error;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(LoginCommand))]
    private bool isBusy;

    public string ServerUrl { get; }

    public bool HasError => !string.IsNullOrWhiteSpace(Error);

    public void SetError(string message) => Error = message;

    [RelayCommand(CanExecute = nameof(CanLogin))]
    private async Task LoginAsync()
    {
        Error = null;

        if (string.IsNullOrWhiteSpace(Email) || string.IsNullOrWhiteSpace(Password))
        {
            Error = "Введите email и пароль";
            return;
        }

        IsBusy = true;
        try
        {
            var user = await _session.LoginAsync(Email.Trim(), Password);
            _currentUser.SetUser(user);
            _navigation.Navigate(_factory.CreateBoards());
        }
        catch (Exception ex)
        {
            Error = UiErrorText.From(ex);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private bool CanLogin() => !IsBusy;

    [RelayCommand]
    private void GoToRegister() => _navigation.Navigate(_factory.CreateRegister());

    [RelayCommand]
    private void OpenAbout() => _about.Open();
}
