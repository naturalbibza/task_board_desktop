using System.Net;
using TaskBoard.Core.Api;
using TaskBoard.Core.Models;

namespace TaskBoard.Core.Tests;

public sealed class UnauthorizedEventTests
{
    private static readonly Uri BaseUri = new("https://example.test/");

    [Fact]
    public async Task ProtectedEndpoint_401_RaisesUnauthorized()
    {
        using var handler = new StatusHandler(HttpStatusCode.Unauthorized);
        using var http = new HttpClient(handler);
        var api = new TaskBoardApiClient(http, BaseUri);
        var raised = 0;
        api.Unauthorized += (_, _) => raised += 1;

        await Assert.ThrowsAsync<ApiException>(() => api.GetBoardsAsync(archived: false));

        Assert.Equal(1, raised);
    }

    [Fact]
    public async Task Login_401_DoesNotRaiseUnauthorized()
    {
        using var handler = new StatusHandler(HttpStatusCode.Unauthorized);
        using var http = new HttpClient(handler);
        var api = new TaskBoardApiClient(http, BaseUri);
        var raised = 0;
        api.Unauthorized += (_, _) => raised += 1;

        await Assert.ThrowsAsync<ApiException>(
            () => api.LoginAsync(new LoginRequest("a@test.dev", "wrong-password")));

        Assert.Equal(0, raised);
    }

    [Fact]
    public async Task ServerError_DoesNotRaiseUnauthorized()
    {
        using var handler = new StatusHandler(HttpStatusCode.InternalServerError);
        using var http = new HttpClient(handler);
        var api = new TaskBoardApiClient(http, BaseUri);
        var raised = 0;
        api.Unauthorized += (_, _) => raised += 1;

        await Assert.ThrowsAsync<ApiException>(() => api.GetBoardsAsync(archived: false));

        Assert.Equal(0, raised);
    }

    private sealed class StatusHandler(HttpStatusCode status) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
            => Task.FromResult(TestHttp.Json(status, """{ "error": { "code": "TEST", "message": "Ошибка" } }"""));
    }
}
