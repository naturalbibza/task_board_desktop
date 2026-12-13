using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TaskBoard.Core.Models;
using TaskBoard.Core.Session;
using TaskBoard.Desktop.Navigation;
using TaskBoard.Desktop.Services;
using TaskBoard.Desktop.State;

namespace TaskBoard.Desktop.ViewModels;

public sealed partial class RegisterViewModel : ObservableObject
{
    private readonly SessionService _session;
    private readonly CurrentUserState _currentUser;
    private readonly INavigationService _navigation;
    private readonly ViewModelFactory _factory;

    public RegisterViewModel(
        SessionService session,
        CurrentUserState currentUser,
        INavigationService navigation,
        ViewModelFactory factory)
    {
        _session = session;
        _currentUser = currentUser;
        _navigation = navigation;
        _factory = factory;
    }

    [ObservableProperty]
    private string name = string.Empty;

    [ObservableProperty]
    private string email = string.Empty;

    [ObservableProperty]
    private string password = string.Empty;

    [ObservableProperty]
    private string confirmPassword = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string? error;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RegisterCommand))]
    private bool isBusy;

    public bool HasError => !string.IsNullOrWhiteSpace(Error);

    [RelayCommand(CanExecute = nameof(CanRegister))]
    private async Task RegisterAsync()
    {
        Error = null;

        if (string.IsNullOrWhiteSpace(Email) || !Email.Contains('@'))
        {
            Error = "Введите корректный email";
            return;
        }

        if (Password.Length < 8)
        {
            Error = "Пароль должен быть не короче 8 символов";
            return;
        }

        if (Password != ConfirmPassword)
        {
            Error = "Пароли не совпадают";
            return;
        }

        IsBusy = true;
        try
        {
            var user = await _session.RegisterAsync(new RegisterRequest(
                Email.Trim(),
                Password,
                string.IsNullOrWhiteSpace(Name) ? null : Name.Trim()));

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

    private bool CanRegister() => !IsBusy;

    [RelayCommand]
    private void GoToLogin() => _navigation.Navigate(_factory.CreateLogin());
}
