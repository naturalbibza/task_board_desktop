using TaskBoard.Core.Models;

namespace TaskBoard.Core.Realtime;

public enum RealtimeConnectionState
{
    Disconnected,
    Connecting,
    Connected,
    Reconnecting,
}

public sealed record PresenceUser(string UserId, string Name);

/// <summary>Базовый тип события сервера. Один обработчик упрощает reducer и тесты.</summary>
public abstract record RealtimeEvent;

public sealed record BoardStateEvent(BoardSnapshot Snapshot) : RealtimeEvent;

public sealed record BoardUpdatedEvent(string BoardId, string Title) : RealtimeEvent;

public sealed record BoardArchivedEvent(string BoardId, DateTimeOffset ArchivedAt) : RealtimeEvent;

public sealed record BoardRestoredEvent(string BoardId) : RealtimeEvent;

public sealed record ColumnCreatedEvent(ColumnDto Column) : RealtimeEvent;

public sealed record ColumnUpdatedEvent(ColumnDto Column) : RealtimeEvent;

public sealed record ColumnMovedEvent(IReadOnlyList<ColumnDto> Columns) : RealtimeEvent;

public sealed record ColumnDeletedEvent(string ColumnId) : RealtimeEvent;

public sealed record CardCreatedEvent(CardDto Card) : RealtimeEvent;

public sealed record CardUpdatedEvent(CardDto Card) : RealtimeEvent;

public sealed record CardsCreatedEvent(IReadOnlyList<CardDto> Cards) : RealtimeEvent;

public sealed record CardMovedEvent(IReadOnlyList<CardDto> Cards) : RealtimeEvent;

public sealed record CardDeletedEvent(string CardId, string ColumnId) : RealtimeEvent;

public sealed record MemberUpdatedEvent(string BoardId, MemberDto Member) : RealtimeEvent;

public sealed record MemberRemovedEvent(string BoardId, string UserId) : RealtimeEvent;

public sealed record PresenceUpdatedEvent(string BoardId, IReadOnlyList<PresenceUser> Users) : RealtimeEvent;

public sealed record EditingChangedEvent(string CardId, string? UserId) : RealtimeEvent;

public sealed record RealtimeErrorEvent(string Code, string Message) : RealtimeEvent;

public sealed record ConnectionStateChangedEvent(RealtimeConnectionState State, string? Reason = null)
    : RealtimeEvent;
