using System.Text.Json;
using TaskBoard.Core.Models;
using TaskBoard.Core.Realtime;

namespace TaskBoard.Core.Tests;

public sealed class RealtimeEventMapperTests
{
    [Fact]
    public void BoardState_ParsesSnapshotAndRole()
    {
        var payload = Payload("""
            {
              "board": {
                "id": "b1", "title": "Доска",
                "createdAt": "2026-12-13T10:00:00.000Z",
                "updatedAt": "2026-12-13T10:00:00.000Z",
                "role": "ADMIN", "archivedAt": null, "favorite": false
              },
              "columns": [],
              "cards": [],
              "members": []
            }
            """);

        var evt = RealtimeEventMapper.Map("board:state", payload);

        var state = Assert.IsType<BoardStateEvent>(evt);
        Assert.Equal(BoardRole.ADMIN, state.Snapshot.Board.Role);
    }

    [Fact]
    public void CardsCreated_ParsesBatch()
    {
        var payload = Payload("""
            {
              "cards": [
                {
                  "id": "card1", "columnId": "c1", "title": "A", "description": null,
                  "position": 1024, "authorId": "u1",
                  "createdAt": "2026-12-13T10:00:00.000Z",
                  "updatedAt": "2026-12-13T10:00:00.000Z"
                }
              ]
            }
            """);

        var evt = RealtimeEventMapper.Map("cards:created", payload);

        var cards = Assert.IsType<CardsCreatedEvent>(evt);
        Assert.Single(cards.Cards);
        Assert.Equal("card1", cards.Cards[0].Id);
    }

    [Fact]
    public void MemberAndPresenceAndEditing_AreParsed()
    {
        var member = RealtimeEventMapper.Map("member:updated", Payload("""
            {
              "boardId": "b1",
              "member": { "id": "u1", "name": "Анна", "email": "a@test.dev", "role": "EDITOR", "description": null, "phone": null, "messengers": [] }
            }
            """));
        var memberEvent = Assert.IsType<MemberUpdatedEvent>(member);
        Assert.Equal(BoardRole.EDITOR, memberEvent.Member.Role);

        var presence = RealtimeEventMapper.Map("presence:update", Payload("""
            { "boardId": "b1", "users": [ { "userId": "u1", "name": "Анна" } ] }
            """));
        var presenceEvent = Assert.IsType<PresenceUpdatedEvent>(presence);
        Assert.Single(presenceEvent.Users);
        Assert.Equal("Анна", presenceEvent.Users[0].Name);

        var editing = RealtimeEventMapper.Map(
            "presence:editing",
            Payload("""{ "cardId": "card1", "userId": "u2" }"""));
        var editingEvent = Assert.IsType<EditingChangedEvent>(editing);
        Assert.Equal("u2", editingEvent.UserId);
    }

    [Fact]
    public void BoardArchived_ParsesDate()
    {
        var evt = RealtimeEventMapper.Map(
            "board:archived",
            Payload("""{ "boardId": "b1", "archivedAt": "2026-12-13T10:00:00.000Z" }"""));

        var archived = Assert.IsType<BoardArchivedEvent>(evt);
        Assert.Equal("b1", archived.BoardId);
        Assert.Equal(DateTimeOffset.Parse("2026-12-13T10:00:00.000Z"), archived.ArchivedAt);
    }

    [Fact]
    public void ErrorAndUnknownEvents_AreMapped()
    {
        var error = RealtimeEventMapper.Map(
            "ws:error",
            Payload("""{ "code": "FORBIDDEN", "message": "Нет прав" }"""));
        var errorEvent = Assert.IsType<RealtimeErrorEvent>(error);
        Assert.Equal("FORBIDDEN", errorEvent.Code);

        Assert.Null(RealtimeEventMapper.Map("unknown:event", Payload("{}")));
    }

    private static JsonElement Payload(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }
}
