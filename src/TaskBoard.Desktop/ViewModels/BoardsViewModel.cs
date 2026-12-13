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

public enum BoardsTab
{
    All,
    Favorites,
    Archive,
}

public sealed record BoardSortOption(string Key, string Label);

public sealed partial class BoardsViewModel : ObservableObject
{
    private readonly TaskBoardApiClient _api;
    private readonly SessionService _session;
    private readonly CurrentUserState _currentUser;
    private readonly INavigationService _navigation;
    private readonly ViewModelFactory _factory;
    private readonly IDialogService _dialogs;
    private readonly IToastService _toasts;
    private readonly IAboutService _about;

    private List<BoardDto> _active = [];
    private List<BoardDto> _archived = [];

    public BoardsViewModel(
        TaskBoardApiClient api,
        SessionService session,
        CurrentUserState currentUser,
        INavigationService navigation,
        ViewModelFactory factory,
        IDialogService dialogs,
        IToastService toasts,
        IAboutService about,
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
        ServerUrl = settings.ServerUrl;
        SelectedSort = SortOptions[0];
    }

    public IReadOnlyList<BoardSortOption> SortOptions { get; } =
    [
        new("updated", "По дате изменения"),
        new("title", "По названию"),
    ];

    public ObservableCollection<BoardDto> VisibleBoards { get; } = [];

    public ObservableCollection<BoardTemplateDto> BoardTemplates { get; } = [];

    public string ServerUrl { get; }

    public string UserName => _currentUser.User?.Name ?? string.Empty;

    public string UserEmail => _currentUser.User?.Email ?? string.Empty;

    public bool HasUnverifiedEmail =>
        _currentUser.EmailVerificationRequired && _currentUser.User?.EmailVerified == false;

    public bool HasError => !string.IsNullOrWhiteSpace(Error);

    public bool IsEmpty => !IsLoading && VisibleBoards.Count == 0;

    public string EmptyMessage
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(SearchText))
            {
                return "Ничего не найдено";
            }

            return SelectedTabIndex switch
            {
                1 => "В избранном пусто",
                2 => "Архив пуст",
                _ => "Досок пока нет",
            };
        }
    }

    [ObservableProperty]
    private string newBoardTitle = string.Empty;

    [ObservableProperty]
    private BoardTemplateDto? selectedTemplate;

    [ObservableProperty]
    private int selectedTabIndex;

    [ObservableProperty]
    private string searchText = string.Empty;

    [ObservableProperty]
    private BoardSortOption selectedSort;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    private bool isLoading;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string? error;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreateBoardCommand))]
    [NotifyCanExecuteChangedFor(nameof(CreateFromTemplateCommand))]
    private bool isCreating;

    partial void OnNewBoardTitleChanged(string value)
    {
        OnPropertyChanged(nameof(CanCreateBoard));
        CreateBoardCommand.NotifyCanExecuteChanged();
    }

    partial void OnSelectedTemplateChanged(BoardTemplateDto? value)
    {
        CreateFromTemplateCommand.NotifyCanExecuteChanged();
    }

    partial void OnSelectedTabIndexChanged(int value) => RefreshVisible();

    partial void OnSearchTextChanged(string value) => RefreshVisible();

    partial void OnSelectedSortChanged(BoardSortOption value) => RefreshVisible();

    public bool CanCreateBoard => !IsCreating && !string.IsNullOrWhiteSpace(NewBoardTitle);

    public async Task LoadAsync()
    {
        if (IsLoading)
        {
            return;
        }

        IsLoading = true;
        Error = null;

        try
        {
            var activeTask = _api.GetBoardsAsync(archived: false);
            var archivedTask = _api.GetBoardsAsync(archived: true);
            await Task.WhenAll(activeTask, archivedTask);

            _active = (await activeTask).Boards.ToList();
            _archived = (await archivedTask).Boards.ToList();

            try
            {
                var templates = await _api.GetBoardTemplatesAsync();
                BoardTemplates.Clear();
                foreach (var template in templates.Templates)
                {
                    BoardTemplates.Add(template);
                }
            }
            catch
            {
                // Шаблоны не обязательны для списка досок — не ломаем экран.
            }
        }
        catch (Exception ex)
        {
            Error = UiErrorText.From(ex);
        }
        finally
        {
            IsLoading = false;
            OnPropertyChanged(nameof(IsEmpty));
            RefreshVisible();
        }
    }

    [RelayCommand]
    private async Task RefreshAsync() => await LoadAsync();

    [RelayCommand]
    private void OpenProfile() => _navigation.Navigate(_factory.CreateProfile());

    [RelayCommand]
    private void OpenAbout() => _about.Open();

    [RelayCommand(CanExecute = nameof(CanCreateBoard))]
    private async Task CreateBoardAsync()
    {
        var title = NewBoardTitle.Trim();
        if (title.Length == 0)
        {
            return;
        }

        IsCreating = true;
        Error = null;
        try
        {
            var response = await _api.CreateBoardAsync(new CreateBoardRequest(title));
            _navigation.Navigate(_factory.CreateBoard(response.Board.Id, response.Board.Title));
        }
        catch (Exception ex)
        {
            Error = UiErrorText.From(ex);
        }
        finally
        {
            IsCreating = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanCreateFromTemplate))]
    private async Task CreateFromTemplateAsync()
    {
        var template = SelectedTemplate;
        if (template is null)
        {
            return;
        }

        var title = string.IsNullOrWhiteSpace(NewBoardTitle) ? template.Title : NewBoardTitle.Trim();
        IsCreating = true;
        Error = null;
        try
        {
            var response = await _api.CreateBoardAsync(new CreateBoardRequest(title, template.Id));
            _navigation.Navigate(_factory.CreateBoard(response.Board.Id, response.Board.Title));
        }
        catch (Exception ex)
        {
            Error = UiErrorText.From(ex);
        }
        finally
        {
            IsCreating = false;
        }
    }

    public bool CanCreateFromTemplate => !IsCreating && SelectedTemplate is not null;

    public void OpenBoard(BoardDto board)
    {
        _navigation.Navigate(_factory.CreateBoard(board.Id, board.Title));
    }

    [RelayCommand]
    private async Task ToggleFavoriteAsync(BoardDto board)
    {
        Error = null;
        try
        {
            var response = await _api.SetFavoriteAsync(board.Id, !board.Favorite);
            _active = Replace(_active, board.Id, b => b with { Favorite = response.Favorite });
            _archived = Replace(_archived, board.Id, b => b with { Favorite = response.Favorite });
            RefreshVisible();
        }
        catch (Exception ex)
        {
            Error = UiErrorText.From(ex);
        }
    }

    [RelayCommand]
    private async Task ArchiveAsync(BoardDto board)
    {
        if (!_dialogs.Confirm(
                "Архив",
                $"Отправить доску «{board.Title}» в архив?\n\nОна станет доступна только для просмотра."))
        {
            return;
        }

        Error = null;
        try
        {
            var response = await _api.ArchiveBoardAsync(board.Id);
            _active = _active.Where(b => b.Id != board.Id).ToList();
            _archived = [response.Board, .. _archived.Where(b => b.Id != board.Id)];
            RefreshVisible();
            _toasts.Show($"Доска «{board.Title}» в архиве", ToastKind.Info);
        }
        catch (Exception ex)
        {
            Error = UiErrorText.From(ex);
        }
    }

    [RelayCommand]
    private async Task RestoreAsync(BoardDto board)
    {
        Error = null;
        try
        {
            var response = await _api.RestoreBoardAsync(board.Id);
            _archived = _archived.Where(b => b.Id != board.Id).ToList();
            _active = [response.Board, .. _active.Where(b => b.Id != board.Id)];
            RefreshVisible();
            _toasts.Show($"Доска «{board.Title}» восстановлена", ToastKind.Success);
        }
        catch (Exception ex)
        {
            Error = UiErrorText.From(ex);
        }
    }

    [RelayCommand]
    private async Task DeleteAsync(BoardDto board)
    {
        if (!_dialogs.Confirm(
                "Удаление",
                $"Удалить доску «{board.Title}»?\n\nЭто действие необратимо."))
        {
            return;
        }

        Error = null;
        try
        {
            await _api.DeleteBoardAsync(board.Id);
            _active = _active.Where(b => b.Id != board.Id).ToList();
            _archived = _archived.Where(b => b.Id != board.Id).ToList();
            RefreshVisible();
            _toasts.Show($"Доска «{board.Title}» удалена", ToastKind.Info);
        }
        catch (Exception ex)
        {
            Error = UiErrorText.From(ex);
        }
    }

    [RelayCommand(CanExecute = nameof(CanLogout))]
    private async Task LogoutAsync()
    {
        IsCreating = true;
        try
        {
            await _session.LogoutAsync();
        }
        catch
        {
            // Локальную сессию очищаем в любом случае.
        }
        finally
        {
            _currentUser.Clear();
            IsCreating = false;
            _navigation.Navigate(_factory.CreateLogin());
        }
    }

    private bool CanLogout() => !IsCreating;

    private void RefreshVisible()
    {
        if (SelectedSort is null)
        {
            return;
        }

        IEnumerable<BoardDto> source = SelectedTabIndex == (int)BoardsTab.Archive ? _archived : _active;
        if (SelectedTabIndex == (int)BoardsTab.Favorites)
        {
            source = source.Where(b => b.Favorite);
        }

        var search = SearchText.Trim();
        if (search.Length > 0)
        {
            source = source.Where(b => b.Title.Contains(search, StringComparison.OrdinalIgnoreCase));
        }

        var ordered = SelectedSort.Key == "title"
            ? source.OrderByDescending(b => b.Favorite).ThenBy(b => b.Title, StringComparer.CurrentCultureIgnoreCase)
            : source.OrderByDescending(b => b.Favorite).ThenByDescending(b => b.UpdatedAt);

        VisibleBoards.Clear();
        foreach (var board in ordered)
        {
            VisibleBoards.Add(board);
        }

        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(EmptyMessage));
    }

    private static List<BoardDto> Replace(
        IReadOnlyList<BoardDto> source,
        string boardId,
        Func<BoardDto, BoardDto> update)
        => source.Select(b => b.Id == boardId ? update(b) : b).ToList();
}
