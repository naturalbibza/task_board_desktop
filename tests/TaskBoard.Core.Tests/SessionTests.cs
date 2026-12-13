using System.Net;
using TaskBoard.Core.Api;
using TaskBoard.Core.Session;

namespace TaskBoard.Core.Tests;

public sealed class SessionTests
{
    [Fact]
    public async Task DpapiSessionStore_RoundTripsAndClears()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var path = Path.Combine(Path.GetTempPath(), $"taskboard-session-{Guid.NewGuid():N}.dat");
        try
        {
            var store = new DpapiSessionStore(path);
            Assert.Null(await store.LoadAsync());

            var session = new StoredSession
            {
                BaseUrl = "https://bibza.ru/",
                Token = "test-token",
                ExpiresAt = DateTimeOffset.UtcNow.AddDays(7),
            };
            await store.SaveAsync(session);

            Assert.True(File.Exists(path));
            var loaded = await store.LoadAsync();
            Assert.NotNull(loaded);
            Assert.Equal(session.BaseUrl, loaded.BaseUrl);
            Assert.Equal(session.Token, loaded.Token);

            await store.ClearAsync();
            Assert.False(File.Exists(path));
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    [Fact]
    public async Task RestoreAsync_ClearsSession_WhenServerReturns401()
    {
        var store = new MemorySessionStore
        {
            Session = new StoredSession
            {
                BaseUrl = "https://example.test/",
                Token = "expired",
            },
        };

        using var handler = new StubHttpMessageHandler(() => TestHttp.Json(
            HttpStatusCode.Unauthorized,
            """{ "error": { "code": "SESSION_INVALID", "message": "Сессия устарела" } }"""));
        using var http = new HttpClient(handler);
        var api = new TaskBoardApiClient(http, new Uri("https://example.test/"));
        var service = new SessionService(api, store);

        var user = await service.RestoreAsync();

        Assert.Null(user);
        Assert.Null(store.Session);
    }

    [Fact]
    public async Task RestoreAsync_ReturnsUser_WhenSessionValid()
    {
        var store = new MemorySessionStore
        {
            Session = new StoredSession
            {
                BaseUrl = "https://example.test/",
                Token = "valid",
            },
        };

        using var handler = new StubHttpMessageHandler(() => TestHttp.Json(
            HttpStatusCode.OK,
            """
            {
              "user": { "id": "u1", "email": "anna@test.dev", "name": "Анна", "emailVerified": true },
              "emailVerificationRequired": false
            }
            """));
        using var http = new HttpClient(handler);
        var api = new TaskBoardApiClient(http, new Uri("https://example.test/"));
        var service = new SessionService(api, store);

        var user = await service.RestoreAsync();

        Assert.NotNull(user);
        Assert.Equal("anna@test.dev", user.Email);
        Assert.NotNull(store.Session);
    }

    private sealed class MemorySessionStore : ISessionStore
    {
        public StoredSession? Session { get; set; }

        public Task<StoredSession?> LoadAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(Session);

        public Task SaveAsync(StoredSession session, CancellationToken cancellationToken = default)
        {
            Session = session;
            return Task.CompletedTask;
        }

        public Task ClearAsync(CancellationToken cancellationToken = default)
        {
            Session = null;
            return Task.CompletedTask;
        }
    }
}
