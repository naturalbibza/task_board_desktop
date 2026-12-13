using System.Text.Json;
using TaskBoard.Core.Api;
using TaskBoard.Core.Models;

namespace TaskBoard.Core.Realtime;

/// <summary>Преобразует имя события + JSON payload в типизированное событие.</summary>
public static class RealtimeEventMapper
{
    public static RealtimeEvent? Map(string eventName, JsonElement payload) => eventName switch
    {
        "board:state" => new BoardStateEvent(Deserialize<BoardSnapshot>(payload)),
        "board:updated" => MapBoardUpdated(payload),
        "board:archived" => MapBoardArchived(payload),
        "board:restored" => MapBoardRestored(payload),
        "column:created" => new ColumnCreatedEvent(Deserialize<ColumnPayload>(payload).Column),
        "column:updated" => new ColumnUpdatedEvent(Deserialize<ColumnPayload>(payload).Column),
        "column:moved" => new ColumnMovedEvent(Deserialize<ColumnsPayload>(payload).Columns),
        "column:deleted" => new ColumnDeletedEvent(Deserialize<ColumnDeletedPayload>(payload).ColumnId),
        "card:created" => new CardCreatedEvent(Deserialize<CardPayload>(payload).Card),
        "card:updated" => new CardUpdatedEvent(Deserialize<CardPayload>(payload).Card),
        "cards:created" => new CardsCreatedEvent(Deserialize<CardsPayload>(payload).Cards),
        "card:moved" => new CardMovedEvent(Deserialize<CardsPayload>(payload).Cards),
        "card:deleted" => MapCardDeleted(payload),
        "member:updated" => MapMemberUpdated(payload),
        "member:removed" => MapMemberRemoved(payload),
        "presence:update" => MapPresence(payload),
        "presence:editing" => MapEditing(payload),
        "ws:error" => MapError(payload),
        _ => null,
    };

    private static RealtimeEvent MapBoardUpdated(JsonElement payload)
    {
        var data = Deserialize<BoardUpdatedPayload>(payload);
        return new BoardUpdatedEvent(data.BoardId, data.Title);
    }

    private static RealtimeEvent MapBoardArchived(JsonElement payload)
    {
        var data = Deserialize<BoardArchivedPayload>(payload);
        return new BoardArchivedEvent(data.BoardId, data.ArchivedAt);
    }

    private static RealtimeEvent MapBoardRestored(JsonElement payload)
        => new BoardRestoredEvent(Deserialize<BoardRestoredPayload>(payload).BoardId);

    private static RealtimeEvent MapCardDeleted(JsonElement payload)
    {
        var data = Deserialize<CardDeletedPayload>(payload);
        return new CardDeletedEvent(data.CardId, data.ColumnId);
    }

    private static RealtimeEvent MapMemberUpdated(JsonElement payload)
    {
        var data = Deserialize<MemberUpdatedPayload>(payload);
        return new MemberUpdatedEvent(data.BoardId, data.Member);
    }

    private static RealtimeEvent MapMemberRemoved(JsonElement payload)
    {
        var data = Deserialize<MemberRemovedPayload>(payload);
        return new MemberRemovedEvent(data.BoardId, data.UserId);
    }

    private static RealtimeEvent MapPresence(JsonElement payload)
    {
        var data = Deserialize<PresencePayload>(payload);
        return new PresenceUpdatedEvent(data.BoardId, data.Users);
    }

    private static RealtimeEvent MapEditing(JsonElement payload)
    {
        var data = Deserialize<EditingPayload>(payload);
        return new EditingChangedEvent(data.CardId, data.UserId);
    }

    private static RealtimeEvent MapError(JsonElement payload)
    {
        var data = Deserialize<WsErrorPayload>(payload);
        return new RealtimeErrorEvent(data.Code, data.Message);
    }

    private static T Deserialize<T>(JsonElement payload)
        => JsonSerializer.Deserialize<T>(payload.GetRawText(), ApiJson.Options)
           ?? throw new JsonException($"Не удалось разобрать событие {typeof(T).Name}");

    private sealed record ColumnPayload(ColumnDto Column);

    private sealed record ColumnsPayload(IReadOnlyList<ColumnDto> Columns);

    private sealed record ColumnDeletedPayload(string ColumnId);

    private sealed record CardPayload(CardDto Card);

    private sealed record CardsPayload(IReadOnlyList<CardDto> Cards);

    private sealed record CardDeletedPayload(string CardId, string ColumnId);

    private sealed record BoardUpdatedPayload(string BoardId, string Title);

    private sealed record BoardArchivedPayload(string BoardId, DateTimeOffset ArchivedAt);

    private sealed record BoardRestoredPayload(string BoardId);

    private sealed record MemberUpdatedPayload(string BoardId, MemberDto Member);

    private sealed record MemberRemovedPayload(string BoardId, string UserId);

    private sealed record PresencePayload(string BoardId, IReadOnlyList<PresenceUser> Users);

    private sealed record EditingPayload(string CardId, string? UserId);

    private sealed record WsErrorPayload(string Code, string Message);
}
