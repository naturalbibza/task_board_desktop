using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TaskBoard.Core.Api;
using TaskBoard.Core.Models;
using TaskBoard.Core.Session;
using TaskBoard.Core.Settings;
using TaskBoard.Desktop.Navigation;
using TaskBoard.Desktop.Services;
using TaskBoard.Desktop.State;

namespace TaskBoard.Desktop.ViewModels;

public sealed partial class ProfileViewModel : ObservableObject
{
    private readonly TaskBoardApiClient _api;
    private readonly SessionService _session;
    private readonly CurrentUserState _currentUser;
    private readonly INavigationService _navigation;
    private readonly ViewModelFactory _factory;
    private readonly IDialogService _dialogs;
    private readonly IToastService _toasts;
    private readonly IAboutService _about;

    public ProfileViewModel(
        TaskBoardApiClient api,
        SessionService session,
        CurrentUserState currentUser,
        INavigationService navigation,
        ViewModelFactory factory,
        IDialogService dialogs,
        IToastService toasts,
        IAboutService about,
        ThemeService theme,
        AppSettings settings)
    {
        _api = api;
        _session = session;
        _currentUser = currentUser;
        _navigation = navigation;
        _factory = factory;
        _dialogs = dialogs;
        _toasts = toasts;
        _about = about;
        Theme = theme;
        ServerUrl = settings.ServerUrl;
        EmailVerificationRequired = currentUser.EmailVerificationRequired;
        EmailVerified = currentUser.User?.EmailVerified ?? false;
    }

    public ThemeService Theme { get; }

    public IReadOnlyList<MessengerTypeOption> MessengerTypes { get; } =
    [
        new("telegram", "Telegram"),
        new("whatsapp", "WhatsApp"),
        new("other", "Другое"),
    ];

    public ObservableCollection<MessengerRowViewModel> Messengers { get; } = [];

    public string ServerUrl { get; }

    public bool HasError => !string.IsNullOrWhiteSpace(Error);

    public bool HasStatus => !string.IsNullOrWhiteSpace(Status);

    public bool CanResendVerification => EmailVerificationRequired && !EmailVerified;

    public string EmailStatusText => EmailVerified ? "Email подтверждён" : "Email не подтверждён";

    [ObservableProperty]
    private string email = string.Empty;

    [ObservableProperty]
    private string name = string.Empty;

    [ObservableProperty]
    private string description = string.Empty;

    [ObservableProperty]
    private string phone = string.Empty;

    [ObservableProperty]
    private string currentPassword = string.Empty;

    [ObservableProperty]
    private string newPassword = string.Empty;

    [ObservableProperty]
    private string confirmPassword = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string? error;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasStatus))]
    private string? status;

    [ObservableProperty]
    private bool isBusy;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanResendVerification))]
    [NotifyPropertyChangedFor(nameof(EmailStatusText))]
    private bool emailVerified;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanResendVerification))]
    private bool emailVerificationRequired;

    public async Task InitializeAsync()
    {
        IsBusy = true;
        Error = null;
        try
        {
            var me = await _api.GetMeAsync();
            _currentUser.SetUser(me.User);
            _currentUser.EmailVerificationRequired = me.EmailVerificationRequired;
            EmailVerificationRequired = me.EmailVerificationRequired;
            EmailVerified = me.User.EmailVerified;

            var profile = await _api.GetProfileAsync();
            Email = profile.User.Email;
            Name = profile.User.Name;
            Description = profile.User.Description ?? string.Empty;
            Phone = profile.User.Phone ?? string.Empty;
            Messengers.Clear();
            foreach (var messenger in profile.User.Messengers)
            {
                Messengers.Add(new MessengerRowViewModel(messenger.Type, messenger.Value));
            }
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

    [RelayCommand]
    private async Task SaveProfileAsync()
    {
        var trimmedName = Name.Trim();
        if (trimmedName.Length == 0)
        {
            Error = "Имя не может быть пустым";
            return;
        }

        IsBusy = true;
        Error = null;
        Status = null;
        try
        {
            var messengers = Messengers
                .Select(m => new MessengerContact { Type = m.SelectedType, Value = m.Value.Trim() })
                .Where(m => m.Value.Length > 0)
                .ToList();

            var response = await _api.UpdateProfileAsync(new UpdateProfileRequest(
                trimmedName,
                string.IsNullOrWhiteSpace(Description) ? null : Description.Trim(),
                string.IsNullOrWhiteSpace(Phone) ? null : Phone.Trim(),
                messengers));

            if (_currentUser.User is { } current)
            {
                _currentUser.SetUser(current with { Name = response.User.Name });
            }

            Status = "Профиль сохранён";
            _toasts.Show("Профиль сохранён", ToastKind.Success);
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

    [RelayCommand]
    private void AddMessenger()
    {
        if (Messengers.Count >= 5)
        {
            return;
        }

        Messengers.Add(new MessengerRowViewModel("telegram", string.Empty));
    }

    [RelayCommand]
    private void RemoveMessenger(MessengerRowViewModel row)
    {
        Messengers.Remove(row);
    }

    [RelayCommand]
    private async Task ChangePasswordAsync()
    {
        if (NewPassword.Length < 8)        {
            Error = "Новый пароль должен быть не короче 8 символов";
            return;
        }

        if (NewPassword != ConfirmPassword)
        {
            Error = "Пароли не совпадают";
            return;
        }

        IsBusy = true;
        Error = null;
        Status = null;
        try
        {
            await _session.ChangePasswordAsync(new ChangePasswordRequest(CurrentPassword, NewPassword));
            CurrentPassword = string.Empty;
            NewPassword = string.Empty;
            ConfirmPassword = string.Empty;
            Status = "Пароль изменён — остальные сессии завершены";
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

    [RelayCommand]
    private async Task LogoutAllAsync()
    {
        if (!_dialogs.Confirm(
                "Сессии",
                "Завершить все сессии, кроме текущей? На других устройствах потребуется повторный вход."))
        {
            return;
        }

        IsBusy = true;
        Error = null;
        Status = null;
        try
        {
            await _session.LogoutAllAsync();
            Status = "Остальные сессии завершены";
            _toasts.Show("Остальные сессии завершены", ToastKind.Success);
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

    [RelayCommand]
    private async Task ResendVerificationAsync()
    {
        IsBusy = true;
        Error = null;
        Status = null;
        try
        {
            var response = await _api.ResendVerificationAsync();
            if (response.AlreadyVerified == true)
            {
                await RefreshCurrentUserAsync();
                Status = "Email уже подтверждён";
            }
            else
            {
                Status = "Письмо отправлено — проверьте почту";
            }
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

    [RelayCommand]
    private void Back() => _navigation.Navigate(_factory.CreateBoards());

    [RelayCommand]
    private void OpenAbout() => _about.Open();

    private async Task RefreshCurrentUserAsync()
    {
        var me = await _api.GetMeAsync();
        _currentUser.SetUser(me.User);
        _currentUser.EmailVerificationRequired = me.EmailVerificationRequired;
        EmailVerificationRequired = me.EmailVerificationRequired;
        EmailVerified = me.User.EmailVerified;
    }
}
