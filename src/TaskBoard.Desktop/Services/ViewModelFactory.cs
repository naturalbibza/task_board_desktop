using Microsoft.Extensions.DependencyInjection;
using TaskBoard.Core.Api;
using TaskBoard.Core.Settings;
using TaskBoard.Desktop.Navigation;
using TaskBoard.Desktop.State;
using TaskBoard.Desktop.ViewModels;

namespace TaskBoard.Desktop.Services;

/// <summary>Создаёт ViewModel'и через DI, чтобы не тащить IServiceProvider в каждый экран.</summary>
public sealed class ViewModelFactory(IServiceProvider services)
{
    public LoginViewModel CreateLogin() => services.GetRequiredService<LoginViewModel>();

    public RegisterViewModel CreateRegister() => services.GetRequiredService<RegisterViewModel>();

    public BoardsViewModel CreateBoards() => services.GetRequiredService<BoardsViewModel>();

    public BoardViewModel CreateBoard(string boardId, string title)
        => new(
            boardId,
            title,
            services.GetRequiredService<TaskBoardApiClient>(),
            services.GetRequiredService<CurrentUserState>(),
            services.GetRequiredService<INavigationService>(),
            this,
            services.GetRequiredService<IDialogService>(),
            services.GetRequiredService<IClipboardService>(),
            services.GetRequiredService<IToastService>(),
            services.GetRequiredService<AppSettings>());

    public ProfileViewModel CreateProfile() => services.GetRequiredService<ProfileViewModel>();

    public IncompatibleViewModel CreateIncompatible(string? apiVersion, string serverUrl)
        => new(apiVersion, serverUrl);
}
