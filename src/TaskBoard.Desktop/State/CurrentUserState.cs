using CommunityToolkit.Mvvm.ComponentModel;
using TaskBoard.Core.Models;

namespace TaskBoard.Desktop.State;

/// <summary>Текущий пользователь и серверный режим подтверждения email для UI.</summary>
public sealed partial class CurrentUserState : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAuthenticated))]
    private UserDto? user;

    [ObservableProperty]
    private bool emailVerificationRequired;

    public bool IsAuthenticated => User is not null;

    public void SetUser(UserDto value)
    {
        ArgumentNullException.ThrowIfNull(value);
        User = value;
    }

    public void Clear()
    {
        User = null;
        EmailVerificationRequired = false;
    }
}
