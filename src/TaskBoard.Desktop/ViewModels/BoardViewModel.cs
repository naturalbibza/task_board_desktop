using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TaskBoard.Core.Api;
using TaskBoard.Core.Models;
using TaskBoard.Core.Permissions;
using TaskBoard.Core.Realtime;
using TaskBoard.Core.Session;
using TaskBoard.Core.Settings;
using TaskBoard.Core.State;
using TaskBoard.Desktop.Navigation;
using TaskBoard.Desktop.Services;
using TaskBoard.Desktop.State;

namespace TaskBoard.Desktop.ViewModels;

public sealed partial class BoardViewModel : ObservableObject, IAsyncDisposable
{
    private readonly TaskBoardApiClient _api;
    private readonly CurrentUserState _currentUser;
    private readonly INavigationService _navigation;
    private readonly ViewModelFactory _factory;
    private readonly IDialogService _dialogs;
    private readonly IClipboardService _clipboard;
    private readonly IToastService _toasts;
    private readonly AppSettings _settings;

    private SocketIoBoardRealtime? _realtime;
    private BoardViewState? _state;
    private CardViewModel? _selectedCard;
    private bool _initialized;
    private bool _disposed;
    private bool _reloading;

    public BoardViewModel(
        string boardId,
        string title,
        TaskBoardApiClient api,
        CurrentUserState currentUser,
        INavigationService navigation,
        ViewModelFactory factory,
        IDialogService dialogs,
        IClipboardService clipboard,
        IToastService toasts,
        AppSettings settings)
    {
        BoardId = boardId;
        Title = title;
        BoardTitleDraft = title;
        _api = api;
        _currentUser = currentUser;
        _navigation = navigation;
        _factory = factory;
        _dialogs = dialogs;
        _clipboard = clipboard;
        _toasts = toasts;
        _settings = settings;
    }

    public string BoardId { get; }

    public ObservableCollection<ColumnViewModel> Columns { get; } = [];

    public IReadOnlyList<MemberDto> Members => _state?.Snapshot.Members ?? [];

    public IReadOnlyList<PresenceUser> OnlineUsers => _state?.OnlineUsers ?? [];

    public bool CanEdit => BoardPermissions.Can(Role, BoardAction.EditContent) && !IsArchived;

    public bool CanEditContent => CanEdit && IsConnected;

    public bool CanRenameBoard => BoardPermissions.Can(Role, BoardAction.RenameBoard) && !IsArchived;

    public bool CanManageBoard => BoardPermissions.Can(Role, BoardAction.ArchiveBoard) && !IsArchived;

    public bool IsOwner => Role == BoardRole.OWNER;

    public bool CanDeleteBoard => Role == BoardRole.OWNER;

    public bool IsReadOnly => !CanEdit;

    public bool IsConnected => ConnectionState == RealtimeConnectionState.Connected;

    public string ConnectionText => ConnectionState switch
    {
        RealtimeConnectionState.Connected => "онлайн",
        RealtimeConnectionState.Connecting => "подключение…",
        RealtimeConnectionState.Reconnecting => "переподключение…",
        _ => "нет связи",
    };

    public string OnlineText => OnlineUsers.Count == 0 ? string.Empty : $"онлайн: {OnlineUsers.Count}";

    public string FavoriteGlyph => IsFavorite ? "★" : "☆";

    public bool HasError => !string.IsNullOrWhiteSpace(Error);

    public bool CanAddColumn => CanEditContent && !string.IsNullOrWhiteSpace(NewColumnTitle);

    public bool CanCreateColumnFromTemplate => CanEditContent && SelectedColumnTemplate is not null;

    public ObservableCollection<ColumnTemplateDto> ColumnTemplates { get; } = [];

    [ObservableProperty]
    private string title;

    [ObservableProperty]
    private BoardRole role = BoardRole.VIEWER;

    [ObservableProperty]
    private bool isArchived;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FavoriteGlyph))]
    private bool isFavorite;

    [ObservableProperty]
    private RealtimeConnectionState connectionState = RealtimeConnectionState.Disconnected;

    [ObservableProperty]
    private bool isLoading;

    [ObservableProperty]
    private bool isCardDragging;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string? error;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanAddColumn))]
    private string newColumnTitle = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanCreateColumnFromTemplate))]
    private ColumnTemplateDto? selectedColumnTemplate;

    [ObservableProperty]
    private bool isMembersDialogOpen;

    [ObservableProperty]
    private MembersDialogViewModel? membersDialog;

    [ObservableProperty]
    private bool isEditingBoardTitle;

    [ObservableProperty]
    private string boardTitleDraft = string.Empty;

    [ObservableProperty]
    private bool isCardDialogOpen;

    [ObservableProperty]
    private string editTitle = string.Empty;

    [ObservableProperty]
    private string editDescription = string.Empty;

    [ObservableProperty]
    private ColumnViewModel? selectedColumn;

    partial void OnRoleChanged(BoardRole value) => NotifyPermissions();

    partial void OnIsArchivedChanged(bool value) => NotifyPermissions();

    partial void OnConnectionStateChanged(RealtimeConnectionState value)
    {
        NotifyPermissions();
        OnPropertyChanged(nameof(ConnectionText));
    }

    partial void OnNewColumnTitleChanged(string value) => AddColumnCommand.NotifyCanExecuteChanged();

    partial void OnSelectedColumnTemplateChanged(ColumnTemplateDto? value)
        => CreateColumnFromTemplateCommand.NotifyCanExecuteChanged();

    public async Task InitializeAsync()
    {
        if (_initialized || _disposed)
        {
            return;
        }

        _initialized = true;
        IsLoading = true;
        Error = null;

        try
        {
            var snapshot = await _api.GetBoardAsync(BoardId);
            ApplySnapshot(snapshot);

            try
            {
                var templates = await _api.GetColumnTemplatesAsync();
                ColumnTemplates.Clear();
                foreach (var template in templates.Templates)
                {
                    ColumnTemplates.Add(template);
                }
            }
            catch
            {
                // Шаблоны не обязательны для работы доски.
            }
        }
        catch (Exception ex)
        {
            Error = UiErrorText.From(ex);
            _initialized = false;
            IsLoading = false;
            return;
        }

        IsLoading = false;
        await ConnectRealtimeAsync();
    }

    private async Task ConnectRealtimeAsync()
    {
        if (_disposed)
        {
            return;
        }

        try
        {
            if (_realtime is null)
            {
                _realtime = new SocketIoBoardRealtime(
                    new Uri(_settings.ServerUrl),
                    () => _api.GetSessionCookie()?.Value);
                _realtime.EventReceived += OnRealtimeEvent;
            }

            await _realtime.ConnectAsync();
            await _realtime.JoinBoardAsync(BoardId);
            Error = null;
        }
        catch (Exception ex)
        {
            ConnectionState = RealtimeConnectionState.Disconnected;
            Error = UiErrorText.From(ex);
        }
    }

    [RelayCommand]
    private async Task RetryAsync()
    {
        Error = null;
        if (_state is null)
        {
            _initialized = false;
            await InitializeAsync();
            return;
        }

        await ConnectRealtimeAsync();
    }

    [RelayCommand]
    private async Task BackAsync()
    {
        await DisposeAsync();
        _navigation.Navigate(_factory.CreateBoards());
    }

    public void OpenCard(CardViewModel card)
    {
        _selectedCard = card;
        EditTitle = card.Title;
        EditDescription = card.Description ?? string.Empty;
        SelectedColumn = Columns.FirstOrDefault(c => c.Id == card.ColumnId);
        IsCardDialogOpen = true;

        if (CanEditContent)
        {
            _ = _realtime?.StartEditingAsync(card.Id);
        }
    }

    [RelayCommand]
    private void CloseCard() => CloseCard(stopEditing: true);

    private void CloseCard(bool stopEditing)
    {
        if (stopEditing && _selectedCard is not null && CanEditContent)
        {
            _ = _realtime?.StopEditingAsync(_selectedCard.Id);
        }

        _selectedCard = null;
        IsCardDialogOpen = false;
    }

    [RelayCommand]
    private async Task SaveCardAsync()
    {
        if (_selectedCard is null)
        {
            return;
        }

        var title = EditTitle.Trim();
        if (title.Length == 0)
        {
            Error = "Заголовок карточки не может быть пустым";
            return;
        }

        if (!RequireEdit())
        {
            return;
        }

        var cardId = _selectedCard.Id;
        var targetColumn = SelectedColumn?.Id ?? _selectedCard.ColumnId;
        var description = string.IsNullOrWhiteSpace(EditDescription) ? null : EditDescription;

        try
        {
            await _realtime!.UpdateCardAsync(cardId, title, description);
            if (!string.IsNullOrWhiteSpace(targetColumn) && targetColumn != _selectedCard.ColumnId)
            {
                await _realtime.MoveCardAsync(cardId, targetColumn, beforeId: null, afterId: null);
            }

            CloseCard();
        }
        catch (Exception ex)
        {
            Error = UiErrorText.From(ex);
        }
    }

    [RelayCommand]
    private async Task DeleteCardAsync()
    {
        if (_selectedCard is null ||
            !_dialogs.Confirm("Удаление", "Удалить карточку?\n\nЭто действие необратимо."))
        {
            return;
        }

        if (!RequireEdit())
        {
            return;
        }

        try
        {
            await _realtime!.DeleteCardAsync(_selectedCard.Id);
            CloseCard(stopEditing: false);
        }
        catch (Exception ex)
        {
            Error = UiErrorText.From(ex);
        }
    }

    [RelayCommand(CanExecute = nameof(CanAddColumn))]
    private async Task AddColumnAsync()
    {
        var title = NewColumnTitle.Trim();
        if (title.Length == 0 || !RequireEdit())
        {
            return;
        }

        try
        {
            await _realtime!.CreateColumnAsync(BoardId, title);
            NewColumnTitle = string.Empty;
        }
        catch (Exception ex)
        {
            Error = UiErrorText.From(ex);
        }
    }

    [RelayCommand(CanExecute = nameof(CanCreateColumnFromTemplate))]
    private async Task CreateColumnFromTemplateAsync()
    {
        var template = SelectedColumnTemplate;
        if (template is null || !RequireEdit())
        {
            return;
        }

        try
        {
            await _realtime!.CreateColumnFromTemplateAsync(BoardId, template.Id);
        }
        catch (Exception ex)
        {
            Error = UiErrorText.From(ex);
        }
    }

    public async Task AddCardAsync(ColumnViewModel column)
    {
        var title = column.NewCardTitle.Trim();
        if (title.Length == 0 || !RequireEdit())
        {
            return;
        }

        try
        {
            await _realtime!.CreateCardAsync(column.Id, title);
            column.NewCardTitle = string.Empty;
        }
        catch (Exception ex)
        {
            Error = UiErrorText.From(ex);
        }
    }

    public async Task RenameColumnAsync(ColumnViewModel column, string title)
    {
        var value = title.Trim();
        if (value.Length == 0 || value == column.Title)
        {
            return;
        }

        if (!RequireEdit())
        {
            return;
        }

        try
        {
            await _realtime!.RenameColumnAsync(column.Id, value);
            column.Title = value;
        }
        catch (Exception ex)
        {
            Error = UiErrorText.From(ex);
        }
    }

    public async Task DeleteColumnAsync(ColumnViewModel column)
    {
        if (!_dialogs.Confirm(
                "Удаление",
                $"Удалить колонку «{column.Title}» вместе с карточками?"))
        {
            return;
        }

        if (!RequireEdit())
        {
            return;
        }

        try
        {
            await _realtime!.DeleteColumnAsync(column.Id);
        }
        catch (Exception ex)
        {
            Error = UiErrorText.From(ex);
        }
    }

    public async Task MoveColumnAsync(ColumnViewModel column, int delta)
    {
        var list = Columns.OrderBy(c => c.Position).ToList();
        var index = list.FindIndex(c => c.Id == column.Id);
        if (index < 0)
        {
            return;
        }

        var targetIndex = Math.Clamp(index + delta, 0, list.Count - 1);
        if (targetIndex == index)
        {
            return;
        }

        await MoveColumnToAsync(column, targetIndex);
    }

    /// <summary>Перемещение колонки на позицию <paramref name="targetIndex"/> (без самой колонки).</summary>
    public async Task MoveColumnToAsync(ColumnViewModel column, int targetIndex)
    {
        if (!RequireEdit())
        {
            return;
        }

        var list = Columns.OrderBy(c => c.Position).ToList();
        var currentIndex = list.FindIndex(c => c.Id == column.Id);
        if (currentIndex < 0)
        {
            return;
        }

        var without = list.Where(c => c.Id != column.Id).ToList();
        var insertIndex = Math.Clamp(targetIndex, 0, without.Count);
        if (insertIndex == currentIndex)
        {
            return;
        }

        var beforeId = insertIndex < without.Count ? without[insertIndex].Id : null;
        var afterId = insertIndex > 0 ? without[insertIndex - 1].Id : null;

        try
        {
            await _realtime!.MoveColumnAsync(column.Id, beforeId, afterId);
        }
        catch (Exception ex)
        {
            Error = UiErrorText.From(ex);
        }
    }

    public async Task SaveColumnAsTemplateAsync(ColumnViewModel column)
    {
        try
        {
            var response = await _api.SaveColumnTemplateAsync(
                new SaveColumnTemplateRequest(column.Id, column.Title));

            if (ColumnTemplates.All(t => t.Id != response.Template.Id))
            {
                ColumnTemplates.Add(response.Template);
            }

            _toasts.Show($"Шаблон колонки «{response.Template.Title}» сохранён", ToastKind.Success);
        }
        catch (Exception ex)
        {
            Error = UiErrorText.From(ex);
        }
    }

    [RelayCommand]
    private async Task SaveBoardAsTemplateAsync()
    {
        try
        {
            var response = await _api.SaveBoardTemplateAsync(
                new SaveBoardTemplateRequest(BoardId, Title));
            _toasts.Show($"Шаблон доски «{response.Template.Title}» сохранён", ToastKind.Success);
        }
        catch (Exception ex)
        {
            Error = UiErrorText.From(ex);
        }
    }

    [RelayCommand]
    private void OpenMembers()
    {
        MembersDialog = new MembersDialogViewModel(
            BoardId,
            Title,
            Role,
            _currentUser.User?.Id ?? string.Empty,
            Members,
            _api,
            _clipboard,
            _toasts,
            _dialogs,
            CloseMembers);

        IsMembersDialogOpen = true;
        _ = MembersDialog.InitializeAsync();
    }

    private void CloseMembers()
    {
        IsMembersDialogOpen = false;
        MembersDialog = null;
    }

    [RelayCommand]
    private void CloseMembersDialog() => CloseMembers();

    /// <summary>Esc с уровня окна: закрывает верхний оверлей доски.</summary>
    public bool TryCloseOverlay()
    {
        if (IsCardDialogOpen)
        {
            CloseCard();
            return true;
        }

        if (IsMembersDialogOpen)
        {
            CloseMembers();
            return true;
        }

        return false;
    }

    [RelayCommand]
    private async Task ToggleFavoriteAsync()
    {
        try
        {
            var response = await _api.SetFavoriteAsync(BoardId, !IsFavorite);
            IsFavorite = response.Favorite;
        }
        catch (Exception ex)
        {
            Error = UiErrorText.From(ex);
        }
    }

    [RelayCommand]
    private void BeginRenameBoard()
    {
        if (!CanRenameBoard)
        {
            return;
        }

        BoardTitleDraft = Title;
        IsEditingBoardTitle = true;
    }

    [RelayCommand]
    private async Task SaveBoardTitleAsync()
    {
        var title = BoardTitleDraft.Trim();
        if (title.Length == 0)
        {
            Error = "Название доски не может быть пустым";
            return;
        }

        if (!CanRenameBoard)
        {
            return;
        }

        if (!IsConnected)
        {
            Error = "Нет соединения — изменение не сохранено";
            return;
        }

        if (title == Title)
        {
            IsEditingBoardTitle = false;
            return;
        }

        try
        {
            await _realtime!.RenameBoardAsync(BoardId, title);
            Title = title;
            IsEditingBoardTitle = false;
        }
        catch (Exception ex)
        {
            Error = UiErrorText.From(ex);
        }
    }

    [RelayCommand]
    private void CancelRenameBoard()
    {
        BoardTitleDraft = Title;
        IsEditingBoardTitle = false;
    }

    [RelayCommand]
    private async Task ArchiveBoardAsync()
    {
        if (!CanManageBoard ||
            !_dialogs.Confirm("Архив", $"Отправить доску «{Title}» в архив? Она станет доступна только для просмотра."))
        {
            return;
        }

        try
        {
            await _api.ArchiveBoardAsync(BoardId);
            IsArchived = true;
            CloseCard();
        }
        catch (Exception ex)
        {
            Error = UiErrorText.From(ex);
        }
    }

    [RelayCommand]
    private async Task RestoreBoardAsync()
    {
        try
        {
            await _api.RestoreBoardAsync(BoardId);
            IsArchived = false;
        }
        catch (Exception ex)
        {
            Error = UiErrorText.From(ex);
        }
    }

    [RelayCommand]
    private async Task DeleteBoardAsync()
    {
        if (!CanDeleteBoard ||
            !_dialogs.Confirm("Удаление", $"Удалить доску «{Title}»?\n\nЭто действие необратимо."))
        {
            return;
        }

        try
        {
            await _api.DeleteBoardAsync(BoardId);
            await DisposeAsync();
            _navigation.Navigate(_factory.CreateBoards());
        }
        catch (Exception ex)
        {
            Error = UiErrorText.From(ex);
        }
    }

    public void MoveCard(string cardId, string targetColumnId, string? beforeId, string? afterId)
    {
        if (!RequireEdit())
        {
            return;
        }

        _ = MoveCardCoreAsync(cardId, targetColumnId, beforeId, afterId);
    }

    private async Task MoveCardCoreAsync(string cardId, string columnId, string? beforeId, string? afterId)
    {
        try
        {
            await _realtime!.MoveCardAsync(cardId, columnId, beforeId, afterId);
        }
        catch (Exception ex)
        {
            Error = UiErrorText.From(ex);
        }
    }

    private bool RequireEdit()
    {
        if (IsArchived)
        {
            Error = "Доска в архиве — доступен только просмотр";
            return false;
        }

        if (!BoardPermissions.Can(Role, BoardAction.EditContent))
        {
            Error = "Недостаточно прав для изменения доски";
            return false;
        }

        if (!IsConnected || _realtime is null)
        {
            Error = "Нет соединения — изменение не сохранено";
            return false;
        }

        return true;
    }

    private void ApplySnapshot(BoardSnapshot snapshot)
    {
        _state = BoardStateReducer.Apply(null, new BoardStateEvent(snapshot), _currentUser.User?.Id);
        if (_state is null)
        {
            return;
        }

        SyncBoardFromState(updateFavorite: true);
        RebuildColumns();
    }

    private void OnRealtimeEvent(object? sender, RealtimeEvent evt)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || _disposed)
        {
            return;
        }

        if (dispatcher.CheckAccess())
        {
            ApplyEvent(evt);
        }
        else
        {
            dispatcher.Invoke(() => ApplyEvent(evt));
        }
    }

    private void ApplyEvent(RealtimeEvent evt)
    {
        if (evt is ConnectionStateChangedEvent connection)
        {
            ConnectionState = connection.State;
            return;
        }

        if (evt is RealtimeErrorEvent error)
        {
            Error = error.Message;
            _toasts.Show(error.Message, ToastKind.Error);
            _ = ReloadSnapshotAsync();
            return;
        }

        _state = BoardStateReducer.Apply(_state, evt, _currentUser.User?.Id);
        if (_state is null)
        {
            return;
        }

        SyncBoardFromState(updateFavorite: evt is BoardStateEvent);
        RebuildColumns();

        if (evt is CardDeletedEvent deleted && _selectedCard?.Id == deleted.CardId)
        {
            CloseCard(stopEditing: false);
        }

        if (IsArchived && IsCardDialogOpen)
        {
            CloseCard();
        }
    }

    private async Task ReloadSnapshotAsync()
    {
        if (_reloading || _disposed)
        {
            return;
        }

        _reloading = true;
        try
        {
            var snapshot = await _api.GetBoardAsync(BoardId);
            ApplySnapshot(snapshot);
        }
        catch (Exception ex)
        {
            Error = UiErrorText.From(ex);
        }
        finally
        {
            _reloading = false;
        }
    }

    private void SyncBoardFromState(bool updateFavorite)
    {
        Title = _state!.Snapshot.Board.Title;
        Role = _state.Snapshot.Board.Role;
        IsArchived = _state.Snapshot.Board.ArchivedAt is not null;
        if (updateFavorite)
        {
            IsFavorite = _state.Snapshot.Board.Favorite;
        }

        OnPropertyChanged(nameof(Members));
        OnPropertyChanged(nameof(OnlineUsers));
        OnPropertyChanged(nameof(OnlineText));
        MembersDialog?.SyncMembers(Members);
        MembersDialog?.UpdateMyRole(Role);
    }

    private void RebuildColumns()
    {
        if (_state is null)
        {
            return;
        }

        var selectedId = _selectedCard?.Id;
        var selectedColumnId = SelectedColumn?.Id ?? _selectedCard?.ColumnId;
        var editing = _state.EditingByCard;
        var members = _state.Snapshot.Members;
        var currentUserId = _currentUser.User?.Id;

        Columns.Clear();
        foreach (var columnDto in _state.Snapshot.Columns.OrderBy(c => c.Position))
        {
            var column = new ColumnViewModel(columnDto, this);
            foreach (var cardDto in _state.Snapshot.Cards
                         .Where(c => c.ColumnId == columnDto.Id)
                         .OrderBy(c => c.Position))
            {
                string? editorName = null;
                if (editing.TryGetValue(cardDto.Id, out var editorId) && editorId != currentUserId)
                {
                    editorName = members.FirstOrDefault(m => m.Id == editorId)?.Name;
                }

                column.Cards.Add(new CardViewModel(
                    cardDto.Id,
                    cardDto.ColumnId,
                    cardDto.Title,
                    cardDto.Description,
                    cardDto.Position,
                    editorName));
            }

            Columns.Add(column);
        }

        if (IsCardDialogOpen)
        {
            SelectedColumn = selectedColumnId is null
                ? null
                : Columns.FirstOrDefault(c => c.Id == selectedColumnId);
        }

        if (selectedId is not null)
        {
            _selectedCard = Columns
                .SelectMany(c => c.Cards)
                .FirstOrDefault(c => c.Id == selectedId);

            if (_selectedCard is null && IsCardDialogOpen)
            {
                _selectedCard = null;
                IsCardDialogOpen = false;
            }
        }

        OnPropertyChanged(nameof(Members));
        OnPropertyChanged(nameof(OnlineUsers));
        OnPropertyChanged(nameof(OnlineText));
    }

    private void NotifyPermissions()
    {
        OnPropertyChanged(nameof(CanEdit));
        OnPropertyChanged(nameof(CanEditContent));
        OnPropertyChanged(nameof(CanRenameBoard));
        OnPropertyChanged(nameof(CanManageBoard));
        OnPropertyChanged(nameof(IsOwner));
        OnPropertyChanged(nameof(CanDeleteBoard));
        OnPropertyChanged(nameof(IsReadOnly));
        OnPropertyChanged(nameof(CanAddColumn));
        OnPropertyChanged(nameof(CanCreateColumnFromTemplate));
        AddColumnCommand.NotifyCanExecuteChanged();
        CreateColumnFromTemplateCommand.NotifyCanExecuteChanged();
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        IsMembersDialogOpen = false;
        MembersDialog = null;

        if (_realtime is not null)
        {
            _realtime.EventReceived -= OnRealtimeEvent;
            try
            {
                await _realtime.LeaveBoardAsync(BoardId);
                await _realtime.DisconnectAsync();
            }
            catch
            {
                // При уходе с доски не мешаем навигации.
            }

            await _realtime.DisposeAsync();
            _realtime = null;
        }
    }
}
