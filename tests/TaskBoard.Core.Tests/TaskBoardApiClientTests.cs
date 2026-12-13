using System.Net;
using System.Text.Json;
using TaskBoard.Core.Api;
using TaskBoard.Core.Models;

namespace TaskBoard.Core.Tests;

public sealed class TaskBoardApiClientTests
{
    private static readonly Uri BaseUri = new("https://example.test/");

    [Fact]
    public async Task GetBoardAsync_ParsesSnapshotAndRole()
    {
        const string json = """
            {
              "board": {
                "id": "b1",
                "title": "Релиз",
                "createdAt": "2026-12-13T10:00:00.000Z",
                "updatedAt": "2026-12-13T10:00:00.000Z",
                "role": "OWNER",
                "archivedAt": null,
                "favorite": true
              },
              "columns": [
                { "id": "c1", "boardId": "b1", "title": "To Do", "position": 1024 }
              ],
              "cards": [],
              "members": []
            }
            """;

        using var handler = new StubHttpMessageHandler(() => TestHttp.Json(HttpStatusCode.OK, json));
        using var http = new HttpClient(handler);
        var api = new TaskBoardApiClient(http, BaseUri);

        var snapshot = await api.GetBoardAsync("b1");

        Assert.Equal("b1", snapshot.Board.Id);
        Assert.Equal(BoardRole.OWNER, snapshot.Board.Role);
        Assert.True(snapshot.Board.Favorite);
        Assert.Single(snapshot.Columns);
        Assert.Equal("/api/boards/b1", handler.RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task ErrorResponse_ThrowsApiExceptionWithCode()
    {
        const string json = """
            { "error": { "code": "FORBIDDEN", "message": "Недостаточно прав" } }
            """;

        using var handler = new StubHttpMessageHandler(() => TestHttp.Json(HttpStatusCode.Forbidden, json));
        using var http = new HttpClient(handler);
        var api = new TaskBoardApiClient(http, BaseUri);

        var exception = await Assert.ThrowsAsync<ApiException>(() => api.GetBoardAsync("b1"));

        Assert.Equal(403, exception.StatusCode);
        Assert.Equal("FORBIDDEN", exception.Code);
        Assert.Equal("Недостаточно прав", exception.Message);
    }

    [Fact]
    public async Task CreateBoardAsync_SendsCamelCaseAndOmitsNullTemplate()
    {
        const string json = """
            {
              "board": {
                "id": "b1",
                "title": "Новая",
                "createdAt": "2026-12-13T10:00:00.000Z",
                "updatedAt": "2026-12-13T10:00:00.000Z",
                "role": "OWNER",
                "archivedAt": null,
                "favorite": false
              }
            }
            """;

        using var handler = new StubHttpMessageHandler(() => TestHttp.Json(HttpStatusCode.Created, json));
        using var http = new HttpClient(handler);
        var api = new TaskBoardApiClient(http, BaseUri);

        var response = await api.CreateBoardAsync(new CreateBoardRequest("Тест"));

        Assert.Equal("b1", response.Board.Id);
        Assert.Equal(HttpMethod.Post, handler.Method);
        Assert.NotNull(handler.Body);
        using var body = JsonDocument.Parse(handler.Body);
        Assert.Equal("Тест", body.RootElement.GetProperty("title").GetString());
        Assert.False(body.RootElement.TryGetProperty("templateId", out _));
    }

    [Fact]
    public async Task UpdateMemberAsync_SerializesRoleAsUpperCaseString()
    {
        const string json = """
            {
              "member": {
                "id": "u1",
                "name": "Анна",
                "email": "anna@test.dev",
                "role": "ADMIN",
                "description": null,
                "phone": null,
                "messengers": []
              }
            }
            """;

        using var handler = new StubHttpMessageHandler(() => TestHttp.Json(HttpStatusCode.OK, json));
        using var http = new HttpClient(handler);
        var api = new TaskBoardApiClient(http, BaseUri);

        var response = await api.UpdateMemberAsync("b1", "u1", BoardRole.ADMIN);

        Assert.Equal(BoardRole.ADMIN, response.Member.Role);
        Assert.Contains("\"role\":\"ADMIN\"", handler.Body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Health_ParsesApiVersionAndVerificationFlag()
    {
        const string json = """
            {
              "status": "ok",
              "service": "task-board-server",
              "apiVersion": "2.0",
              "emailVerificationRequired": false
            }
            """;

        using var handler = new StubHttpMessageHandler(() => TestHttp.Json(HttpStatusCode.OK, json));
        using var http = new HttpClient(handler);
        var api = new TaskBoardApiClient(http, BaseUri);

        var health = await api.GetHealthAsync();

        Assert.Equal("ok", health.Status);
        Assert.Equal("2.0", health.ApiVersion);
        Assert.False(health.EmailVerificationRequired);
    }

    [Fact]
    public async Task SessionCookie_CanBeSetAndCleared()
    {
        using var handler = new StubHttpMessageHandler(() => TestHttp.Json(HttpStatusCode.OK, "{}"));
        using var http = new HttpClient(handler);
        var api = new TaskBoardApiClient(http, BaseUri);

        api.SetSessionCookie("abc", DateTimeOffset.UtcNow.AddDays(1));
        Assert.Equal("abc", api.GetSessionCookie()?.Value);

        api.ClearSessionCookie();
        Assert.Null(api.GetSessionCookie());
    }
}
