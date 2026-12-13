namespace TaskBoard.Core.Realtime;

/// <summary>
/// Транспорт реального времени. Все методы — только отправка намерений;
/// окончательное состояние приходит событиями.
/// </summary>
public interface IBoardRealtime : IAsyncDisposable
{
    event EventHandler<RealtimeEvent>? EventReceived;

    RealtimeConnectionState State { get; }

    string? CurrentBoardId { get; }

    Task ConnectAsync(CancellationToken cancellationToken = default);

    Task DisconnectAsync(CancellationToken cancellationToken = default);

    Task JoinBoardAsync(string boardId, CancellationToken cancellationToken = default);

    Task LeaveBoardAsync(string boardId, CancellationToken cancellationToken = default);

    Task CreateColumnAsync(string boardId, string title, CancellationToken cancellationToken = default);

    Task CreateColumnFromTemplateAsync(
        string boardId,
        string templateId,
        string? title = null,
        CancellationToken cancellationToken = default);

    Task RenameColumnAsync(string columnId, string title, CancellationToken cancellationToken = default);

    Task MoveColumnAsync(
        string columnId,
        string? beforeId,
        string? afterId,
        CancellationToken cancellationToken = default);

    Task DeleteColumnAsync(string columnId, CancellationToken cancellationToken = default);

    Task CreateCardAsync(
        string columnId,
        string title,
        string? description = null,
        CancellationToken cancellationToken = default);

    Task UpdateCardAsync(
        string cardId,
        string title,
        string? description,
        CancellationToken cancellationToken = default);

    Task MoveCardAsync(
        string cardId,
        string toColumnId,
        string? beforeId,
        string? afterId,
        CancellationToken cancellationToken = default);

    Task DeleteCardAsync(string cardId, CancellationToken cancellationToken = default);

    Task RenameBoardAsync(string boardId, string title, CancellationToken cancellationToken = default);

    Task StartEditingAsync(string cardId, CancellationToken cancellationToken = default);

    Task StopEditingAsync(string cardId, CancellationToken cancellationToken = default);
}
