using Microsoft.Extensions.DependencyInjection;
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
            services.GetRequiredService<Navigation.INavigationService>(),
            this);

    public IncompatibleViewModel CreateIncompatible(string? apiVersion, string serverUrl)
        => new(apiVersion, serverUrl);
}
