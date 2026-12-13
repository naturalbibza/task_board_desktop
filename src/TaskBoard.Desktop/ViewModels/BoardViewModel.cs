using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TaskBoard.Desktop.Navigation;
using TaskBoard.Desktop.Services;

namespace TaskBoard.Desktop.ViewModels;

/// <summary>Пока заглушка доски: полноценный экран появится в фазе 7.</summary>
public sealed partial class BoardViewModel : ObservableObject
{
    private readonly INavigationService _navigation;
    private readonly ViewModelFactory _factory;

    public BoardViewModel(
        string boardId,
        string title,
        INavigationService navigation,
        ViewModelFactory factory)
    {
        BoardId = boardId;
        Title = title;
        _navigation = navigation;
        _factory = factory;
    }

    public string BoardId { get; }

    public string Title { get; }

    [RelayCommand]
    private void Back() => _navigation.Navigate(_factory.CreateBoards());
}
