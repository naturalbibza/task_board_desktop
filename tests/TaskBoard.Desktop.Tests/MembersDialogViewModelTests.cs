using System.Net;
using System.Net.Http;
using System.Text;
using TaskBoard.Core.Api;
using TaskBoard.Core.Models;
using TaskBoard.Desktop.Services;
using TaskBoard.Desktop.ViewModels;

namespace TaskBoard.Desktop.Tests;

public sealed class MembersDialogViewModelTests
{
    private static readonly DateTimeOffset Expires = DateTimeOffset.Parse("2026-12-20T10:00:00Z");

    [Fact]
    public async Task ChangeRole_RemoveMember_CreateInvite()
    {
        using var handler = new StubHandler(request =>
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path.EndsWith("/invites", StringComparison.Ordinal) && request.Method == HttpMethod.Get)
            {
                return Json("""{ "invites": [] }""");
            }

            if (path.EndsWith("/members/u2", StringComparison.Ordinal) && request.Method == HttpMethod.Patch)
            {
                return Json("""
                    { "member": { "id": "u2", "name": "Борис", "email": "b@test.dev", "role": "ADMIN", "description": null, "phone": null, "messengers": [] } }
                    """);
            }

            if (path.EndsWith("/members/u2", StringComparison.Ordinal) && request.Method == HttpMethod.Delete)
            {
                return Json("""{ "ok": true, "revokedInvites": 0 }""");
            }

            if (path.EndsWith("/invites", StringComparison.Ordinal) && request.Method == HttpMethod.Post)
            {
                return Json("""
                    {
                      "invite": { "id": "i1", "token": "token-1", "expiresAt": "2026-12-20T10:00:00.000Z", "revoked": false, "role": "EDITOR", "email": null },
                      "emailSent": true
                    }
                    """, HttpStatusCode.Created);
            }

            return Json("{}", HttpStatusCode.NotFound);
        });

        using var http = new HttpClient(handler);
        var api = new TaskBoardApiClient(http, new Uri("https://example.test/"));
        var closed = false;
        var viewModel = new MembersDialogViewModel(
            "b1",
            "Доска",
            BoardRole.OWNER,
            "u1",
            [
                new MemberDto { Id = "u1", Name = "Анна", Email = "a@test.dev", Role = BoardRole.OWNER },
                new MemberDto { Id = "u2", Name = "Борис", Email = "b@test.dev", Role = BoardRole.EDITOR },
            ],
            api,
            new FakeClipboard(),
            new FakeToasts(),
            new YesDialog(),
            () => closed = true);

        await viewModel.InitializeAsync();
        var member = viewModel.Members.Single(m => m.Id == "u2");

        await viewModel.SetAdminCommand.ExecuteAsync(member);
        member = viewModel.Members.Single(m => m.Id == "u2");
        Assert.Equal(BoardRole.ADMIN, member.Role);

        await viewModel.CreateInviteCommand.ExecuteAsync(null);
        Assert.True(viewModel.HasInvites);
        Assert.Equal("i1", viewModel.Invites[0].Id);

        await viewModel.RemoveMemberCommand.ExecuteAsync(member);
        Assert.DoesNotContain(viewModel.Members, m => m.Id == "u2");

        viewModel.CloseCommand.Execute(null);
        Assert.True(closed);
    }

    private static HttpResponseMessage Json(string json, HttpStatusCode status = HttpStatusCode.OK)
        => new(status)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        };

    private sealed class FakeClipboard : IClipboardService
    {
        public string? Text { get; private set; }

        public void SetText(string text) => Text = text;
    }

    private sealed class FakeToasts : IToastService
    {
        public List<string> Messages { get; } = [];

        public void Show(string message, ToastKind kind = ToastKind.Info) => Messages.Add(message);
    }

    private sealed class YesDialog : IDialogService
    {
        public bool Confirm(string title, string message) => true;
    }

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
            => Task.FromResult(responder(request));
    }
}
