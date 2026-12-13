using TaskBoard.Core.Models;

namespace TaskBoard.Core.State;

public sealed record BoardViewState
{
    public required BoardSnapshot Snapshot { get; init; }

    public IReadOnlyList<Realtime.PresenceUser> OnlineUsers { get; init; } = [];

    public IReadOnlyDictionary<string, string> EditingByCard { get; init; } =
        new Dictionary<string, string>();
}

/// <summary>
/// Применяет дельта-события к снапшоту доски. Чистая функция без UI:
/// удобно тестировать и использовать в ViewModel.
/// </summary>
public static class BoardStateReducer
{
    public static BoardViewState? Apply(
        BoardViewState? state,
        Realtime.RealtimeEvent evt,
        string? currentUserId = null)
    {
        if (evt is Realtime.BoardStateEvent stateEvent)
        {
            return new BoardViewState { Snapshot = Sort(stateEvent.Snapshot) };
        }

        if (state is null)
        {
            return null;
        }

        return evt switch
        {
            Realtime.BoardUpdatedEvent e => UpdateBoard(state, s => s with { Board = s.Board with { Title = e.Title } }),
            Realtime.BoardArchivedEvent e => UpdateBoard(state, s => s with { Board = s.Board with { ArchivedAt = e.ArchivedAt } }),
            Realtime.BoardRestoredEvent => UpdateBoard(state, s => s with { Board = s.Board with { ArchivedAt = null } }),
            Realtime.ColumnCreatedEvent e => UpdateBoard(state, s => WithColumns(s, Upsert(s.Columns, e.Column, c => c.Id))),
            Realtime.ColumnUpdatedEvent e => UpdateBoard(state, s => WithColumns(s, Upsert(s.Columns, e.Column, c => c.Id))),
            Realtime.ColumnMovedEvent e => UpdateBoard(state, s => WithColumns(s, Merge(s.Columns, e.Columns, c => c.Id))),
            Realtime.ColumnDeletedEvent e => UpdateBoard(state, s => DeleteColumn(s, e.ColumnId)),
            Realtime.CardCreatedEvent e => UpdateBoard(state, s => WithCards(s, Upsert(s.Cards, e.Card, c => c.Id))),
            Realtime.CardUpdatedEvent e => UpdateBoard(state, s => WithCards(s, Upsert(s.Cards, e.Card, c => c.Id))),
            Realtime.CardsCreatedEvent e => UpdateBoard(state, s => WithCards(s, Merge(s.Cards, e.Cards, c => c.Id))),
            Realtime.CardMovedEvent e => UpdateBoard(state, s => WithCards(s, Merge(s.Cards, e.Cards, c => c.Id))),
            Realtime.CardDeletedEvent e => UpdateBoard(state, s => WithCards(s, s.Cards.Where(c => c.Id != e.CardId).ToList())),
            Realtime.MemberUpdatedEvent e => UpdateBoard(state, s => UpdateMember(s, e.Member, currentUserId)),
            Realtime.MemberRemovedEvent e => UpdateBoard(state, s => s with
            {
                Members = s.Members.Where(m => m.Id != e.UserId).ToList(),
            }),
            Realtime.PresenceUpdatedEvent e => state with { OnlineUsers = e.Users },
            Realtime.EditingChangedEvent e => WithEditing(state, e.CardId, e.UserId),
            Realtime.ConnectionStateChangedEvent or Realtime.RealtimeErrorEvent => state,
            _ => state,
        };
    }

    private static BoardViewState UpdateBoard(BoardViewState state, Func<BoardSnapshot, BoardSnapshot> update)
        => state with { Snapshot = Sort(update(state.Snapshot)) };

    private static BoardSnapshot WithColumns(BoardSnapshot snapshot, IReadOnlyList<ColumnDto> columns)
        => snapshot with { Columns = columns };

    private static BoardSnapshot WithCards(BoardSnapshot snapshot, IReadOnlyList<CardDto> cards)
        => snapshot with { Cards = cards };

    private static BoardSnapshot DeleteColumn(BoardSnapshot snapshot, string columnId)
        => snapshot with
        {
            Columns = snapshot.Columns.Where(c => c.Id != columnId).ToList(),
            Cards = snapshot.Cards.Where(c => c.ColumnId != columnId).ToList(),
        };

    private static BoardSnapshot UpdateMember(BoardSnapshot snapshot, MemberDto member, string? currentUserId)
    {
        var members = Upsert(snapshot.Members, member, m => m.Id);
        var board = member.Id == currentUserId
            ? snapshot.Board with { Role = member.Role }
            : snapshot.Board;
        return snapshot with { Members = members, Board = board };
    }

    private static BoardViewState WithEditing(BoardViewState state, string cardId, string? userId)
    {
        var editing = new Dictionary<string, string>(state.EditingByCard, StringComparer.Ordinal);
        if (userId is null)
        {
            editing.Remove(cardId);
        }
        else
        {
            editing[cardId] = userId;
        }

        return state with { EditingByCard = editing };
    }

    private static IReadOnlyList<T> Upsert<T>(IReadOnlyList<T> source, T item, Func<T, string> id)
    {
        var list = source.Where(x => id(x) != id(item)).Append(item).ToList();
        return list;
    }

    private static IReadOnlyList<T> Merge<T>(
        IReadOnlyList<T> source,
        IReadOnlyList<T> updates,
        Func<T, string> id)
    {
        var updateMap = updates.ToDictionary(id, StringComparer.Ordinal);
        var result = new List<T>(source.Count + updates.Count);
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var item in source)
        {
            var key = id(item);
            seen.Add(key);
            result.Add(updateMap.TryGetValue(key, out var updated) ? updated : item);
        }

        foreach (var update in updates)
        {
            if (seen.Add(id(update)))
            {
                result.Add(update);
            }
        }

        return result;
    }

    private static BoardSnapshot Sort(BoardSnapshot snapshot) => snapshot with
    {
        Columns = snapshot.Columns.OrderBy(c => c.Position).ToList(),
        Cards = snapshot.Cards.OrderBy(c => c.Position).ToList(),
    };
}
