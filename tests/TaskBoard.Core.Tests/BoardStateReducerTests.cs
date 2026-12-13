using TaskBoard.Core.Models;
using TaskBoard.Core.Realtime;
using TaskBoard.Core.State;

namespace TaskBoard.Core.Tests;

public sealed class BoardStateReducerTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-12-13T10:00:00Z");

    [Fact]
    public void BoardState_SortsColumnsAndCardsByPosition()
    {
        var snapshot = Snapshot(
            columns:
            [
                Column("c2", 2048),
                Column("c1", 1024),
            ],
            cards:
            [
                Card("card2", "c1", 2048),
                Card("card1", "c1", 1024),
            ]);

        var state = BoardStateReducer.Apply(null, new BoardStateEvent(snapshot));

        Assert.NotNull(state);
        Assert.Equal(["c1", "c2"], state.Snapshot.Columns.Select(c => c.Id));
        Assert.Equal(["card1", "card2"], state.Snapshot.Cards.Select(c => c.Id));
    }

    [Fact]
    public void BoardEvents_UpdateTitleAndArchive()
    {
        var state = State();

        var archived = BoardStateReducer.Apply(state, new BoardArchivedEvent("b1", Now));
        Assert.NotNull(archived);
        Assert.Equal(Now, archived.Snapshot.Board.ArchivedAt);

        var restored = BoardStateReducer.Apply(archived, new BoardRestoredEvent("b1"));
        Assert.NotNull(restored);
        Assert.Null(restored.Snapshot.Board.ArchivedAt);

        var renamed = BoardStateReducer.Apply(restored, new BoardUpdatedEvent("b1", "Новое имя"));
        Assert.NotNull(renamed);
        Assert.Equal("Новое имя", renamed.Snapshot.Board.Title);
    }

    [Fact]
    public void ColumnCreated_AddsAndSorts()
    {
        var state = State();

        var next = BoardStateReducer.Apply(state, new ColumnCreatedEvent(Column("c0", 512)));

        Assert.NotNull(next);
        Assert.Equal(["c0", "c1", "c2"], next.Snapshot.Columns.Select(c => c.Id));
    }

    [Fact]
    public void ColumnMoved_MergesAndSorts()
    {
        var state = State();

        var next = BoardStateReducer.Apply(
            state,
            new ColumnMovedEvent([Column("c1", 3072), Column("c2", 1024)]));

        Assert.NotNull(next);
        Assert.Equal(["c2", "c1"], next.Snapshot.Columns.Select(c => c.Id));
    }

    [Fact]
    public void ColumnDeleted_RemovesColumnAndItsCards()
    {
        var state = State();

        var next = BoardStateReducer.Apply(state, new ColumnDeletedEvent("c1"));

        Assert.NotNull(next);
        Assert.DoesNotContain(next.Snapshot.Columns, c => c.Id == "c1");
        Assert.DoesNotContain(next.Snapshot.Cards, c => c.ColumnId == "c1");
    }

    [Fact]
    public void CardEvents_AddUpdateMoveDelete()
    {
        var state = State();

        var added = BoardStateReducer.Apply(state, new CardCreatedEvent(Card("card3", "c2", 1024)));
        Assert.NotNull(added);
        Assert.Contains(added.Snapshot.Cards, c => c.Id == "card3");

        var updated = BoardStateReducer.Apply(
            added,
            new CardUpdatedEvent(Card("card3", "c2", 1024) with { Title = "Изменена" }));
        Assert.NotNull(updated);
        Assert.Equal("Изменена", updated.Snapshot.Cards.Single(c => c.Id == "card3").Title);

        var moved = BoardStateReducer.Apply(
            updated,
            new CardMovedEvent([Card("card3", "c1", 1536)]));
        Assert.NotNull(moved);
        Assert.Equal("c1", moved.Snapshot.Cards.Single(c => c.Id == "card3").ColumnId);

        var deleted = BoardStateReducer.Apply(moved, new CardDeletedEvent("card3", "c1"));
        Assert.NotNull(deleted);
        Assert.DoesNotContain(deleted.Snapshot.Cards, c => c.Id == "card3");
    }

    [Fact]
    public void MemberUpdated_UpdatesOwnRoleOnly()
    {
        var state = State();

        var updated = BoardStateReducer.Apply(
            state,
            new MemberUpdatedEvent("b1", Member("u1", BoardRole.ADMIN)),
            currentUserId: "u1");

        Assert.NotNull(updated);
        Assert.Equal(BoardRole.ADMIN, updated.Snapshot.Board.Role);

        var other = BoardStateReducer.Apply(
            state,
            new MemberUpdatedEvent("b1", Member("u2", BoardRole.VIEWER)),
            currentUserId: "u1");

        Assert.NotNull(other);
        Assert.Equal(BoardRole.OWNER, other.Snapshot.Board.Role);
        Assert.Equal(BoardRole.VIEWER, other.Snapshot.Members.Single(m => m.Id == "u2").Role);
    }

    [Fact]
    public void MemberRemoved_RemovesMember()
    {
        var state = State();

        var next = BoardStateReducer.Apply(state, new MemberRemovedEvent("b1", "u2"));

        Assert.NotNull(next);
        Assert.DoesNotContain(next.Snapshot.Members, m => m.Id == "u2");
    }

    [Fact]
    public void PresenceAndEditing_AreApplied()
    {
        var state = State();

        var presence = BoardStateReducer.Apply(
            state,
            new PresenceUpdatedEvent("b1", [new PresenceUser("u2", "Борис")]));
        Assert.NotNull(presence);
        Assert.Single(presence.OnlineUsers);

        var editing = BoardStateReducer.Apply(
            presence,
            new EditingChangedEvent("card1", "u2"));
        Assert.NotNull(editing);
        Assert.Equal("u2", editing.EditingByCard["card1"]);

        var stopped = BoardStateReducer.Apply(editing, new EditingChangedEvent("card1", null));
        Assert.NotNull(stopped);
        Assert.False(stopped.EditingByCard.ContainsKey("card1"));
    }

    [Fact]
    public void DeltaBeforeSnapshot_IsIgnored()
    {
        var next = BoardStateReducer.Apply(null, new CardCreatedEvent(Card("card1", "c1", 1024)));
        Assert.Null(next);
    }

    [Fact]
    public void ConnectionAndErrorEvents_DoNotChangeState()
    {
        var state = State();

        var next = BoardStateReducer.Apply(state, new ConnectionStateChangedEvent(RealtimeConnectionState.Reconnecting));
        Assert.Same(state, next);

        var withError = BoardStateReducer.Apply(next, new RealtimeErrorEvent("FORBIDDEN", "Нет прав"));
        Assert.Same(state, withError);
    }

    private static BoardViewState State() => new() { Snapshot = Snapshot() };

    private static BoardSnapshot Snapshot(
        IReadOnlyList<ColumnDto>? columns = null,
        IReadOnlyList<CardDto>? cards = null)
        => new()
        {
            Board = new BoardDto
            {
                Id = "b1",
                Title = "Доска",
                CreatedAt = Now,
                UpdatedAt = Now,
                Role = BoardRole.OWNER,
            },
            Columns = columns ?? [Column("c1", 1024), Column("c2", 2048)],
            Cards = cards ?? [Card("card1", "c1", 1024), Card("card2", "c2", 1024)],
            Members = [Member("u1", BoardRole.OWNER), Member("u2", BoardRole.EDITOR)],
        };

    private static ColumnDto Column(string id, double position) => new()
    {
        Id = id,
        BoardId = "b1",
        Title = id,
        Position = position,
    };

    private static CardDto Card(string id, string columnId, double position) => new()
    {
        Id = id,
        ColumnId = columnId,
        Title = id,
        Position = position,
        AuthorId = "u1",
        CreatedAt = Now,
        UpdatedAt = Now,
    };

    private static MemberDto Member(string id, BoardRole role) => new()
    {
        Id = id,
        Name = id,
        Email = $"{id}@test.dev",
        Role = role,
    };
}
