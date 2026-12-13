using System.Net;
using System.Net.Http;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using TaskBoard.Core.Api;
using TaskBoard.Core.Models;
using TaskBoard.Core.Session;
using TaskBoard.Core.Settings;
using TaskBoard.Desktop.Navigation;
using TaskBoard.Desktop.Services;
using TaskBoard.Desktop.State;
using TaskBoard.Desktop.ViewModels;

namespace TaskBoard.Desktop.Tests;

public sealed class BoardsViewModelTests
{
    [Fact]
    public async Task LoadAndFilter_SearchFavoritesSort()
    {
        using var handler = new StubHandler(request =>
        {
            var path = request.RequestUri!.PathAndQuery;
            return path switch
            {
                "/api/boards" => Json(ActiveJson),
                "/api/boards?archived=1" => Json(ArchivedJson),
                "/api/board-templates" => Json("""{ "templates": [] }"""),
                _ => Json("{}", HttpStatusCode.NotFound),
            };
        });
        using var http = new HttpClient(handler);
        var api = new TaskBoardApiClient(http, new Uri("https://example.test/"));
        var session = new SessionService(api, new MemorySessionStore());
        var current = new CurrentUserState();
        current.SetUser(new UserDto
        {
            Id = "u1",
            Email = "anna@test.dev",
            Name = "Анна",
            EmailVerified = true,
        });

        var factory = new ViewModelFactory(new ServiceCollection().BuildServiceProvider());
        var viewModel = new BoardsViewModel(
            api,
            session,
            current,
            new NavigationService(),
            factory,
            new NoDialogService(),
            new NoToasts(),
            new NoAbout(),
            new AppSettings());

        await viewModel.LoadAsync();

        Assert.Equal(["Fav", "Beta", "Alpha"], viewModel.VisibleBoards.Select(b => b.Title));

        viewModel.SearchText = "alpha";
        Assert.Equal(["Alpha"], viewModel.VisibleBoards.Select(b => b.Title));

        viewModel.SearchText = string.Empty;
        viewModel.SelectedTabIndex = (int)BoardsTab.Favorites;
        Assert.Equal(["Fav"], viewModel.VisibleBoards.Select(b => b.Title));

        viewModel.SelectedTabIndex = (int)BoardsTab.All;
        viewModel.SelectedSort = viewModel.SortOptions[1];
        Assert.Equal(["Fav", "Alpha", "Beta"], viewModel.VisibleBoards.Select(b => b.Title));

        viewModel.SelectedTabIndex = (int)BoardsTab.Archive;
        Assert.Equal(["Archived"], viewModel.VisibleBoards.Select(b => b.Title));
    }

    private const string ActiveJson = """
        {
          "boards": [
            { "id": "b1", "title": "Fav", "createdAt": "2026-12-10T10:00:00.000Z", "updatedAt": "2026-12-10T10:00:00.000Z", "role": "OWNER", "archivedAt": null, "favorite": true },
            { "id": "b2", "title": "Beta", "createdAt": "2026-12-13T10:00:00.000Z", "updatedAt": "2026-12-13T10:00:00.000Z", "role": "OWNER", "archivedAt": null, "favorite": false },
            { "id": "b3", "title": "Alpha", "createdAt": "2026-12-12T10:00:00.000Z", "updatedAt": "2026-12-12T10:00:00.000Z", "role": "EDITOR", "archivedAt": null, "favorite": false }
          ]
        }
        """;

    private const string ArchivedJson = """
        {
          "boards": [
            { "id": "b9", "title": "Archived", "createdAt": "2026-12-09T10:00:00.000Z", "updatedAt": "2026-12-09T10:00:00.000Z", "role": "OWNER", "archivedAt": "2026-12-09T11:00:00.000Z", "favorite": false }
          ]
        }
        """;

    private static HttpResponseMessage Json(string json, HttpStatusCode status = HttpStatusCode.OK)
        => new(status)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        };

    private sealed class NoDialogService : IDialogService
    {
        public bool Confirm(string title, string message) => false;
    }

    private sealed class NoToasts : IToastService
    {
        public void Show(string message, ToastKind kind = ToastKind.Info)
        {
        }
    }

    private sealed class NoAbout : IAboutService
    {
        public void Open()
        {
        }
    }

    private sealed class MemorySessionStore : ISessionStore
    {
        public Task<StoredSession?> LoadAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<StoredSession?>(null);

        public Task SaveAsync(StoredSession session, CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public Task ClearAsync(CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
            => Task.FromResult(responder(request));
    }
}
