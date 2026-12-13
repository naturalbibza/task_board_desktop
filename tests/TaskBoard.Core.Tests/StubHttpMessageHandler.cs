using System.Net;
using System.Text;

namespace TaskBoard.Core.Tests;

internal sealed class StubHttpMessageHandler(Func<HttpResponseMessage> responder) : HttpMessageHandler
{
    public HttpMethod? Method { get; private set; }

    public Uri? RequestUri { get; private set; }

    public string? Body { get; private set; }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        Method = request.Method;
        RequestUri = request.RequestUri;
        Body = request.Content is null
            ? null
            : await request.Content.ReadAsStringAsync(cancellationToken);

        return responder();
    }
}

internal static class TestHttp
{
    public static HttpResponseMessage Json(HttpStatusCode status, string json)
        => new(status)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        };
}
