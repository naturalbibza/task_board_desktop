// Smoke фазы 4: проверяет Core API + SocketIoBoardRealtime + reducer на проде.
// Запуск: dotnet run --project spike/TaskBoard.RealtimeSpike -c Release
using System.Net;
using TaskBoard.Core.Api;
using TaskBoard.Core.Models;
using TaskBoard.Core.Realtime;
using TaskBoard.Core.State;

const string BaseUrl = "https://bibza.ru";
var email = $"desktop-rt-{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}@test.dev";
var results = new List<string>();

void Check(string name, bool ok, string? extra = null)
{
    results.Add($"{(ok ? "OK  " : "FAIL")} {name}{(extra is null ? "" : $" — {extra}")}");
    Console.WriteLine(results[^1]);
}

var handler = new HttpClientHandler
{
    CookieContainer = new CookieContainer(),
    UseCookies = true,
};
using var http = new HttpClient(handler) { BaseAddress = new Uri(BaseUrl) };
var api = new TaskBoardApiClient(http, new Uri(BaseUrl), handler.CookieContainer);
string? boardId = null;
SocketIoBoardRealtime? realtime = null;

try
{
    var registered = await api.RegisterAsync(new RegisterRequest(email, "password123", "Realtime Spike"));
    Check("регистрация", registered.User.Email == email);
    Check("cookie сессии", api.GetSessionCookie() is not null);

    var created = await api.CreateBoardAsync(new CreateBoardRequest("Realtime spike"));
    boardId = created.Board.Id;
    var snapshot = await api.GetBoardAsync(boardId);
    var columnId = snapshot.Columns[0].Id;
    Check("доска и колонка созданы", snapshot.Columns.Count > 0);

    realtime = new SocketIoBoardRealtime(new Uri(BaseUrl), () => api.GetSessionCookie()?.Value);
    var stateTcs = new TaskCompletionSource<BoardViewState?>(TaskCreationOptions.RunContinuationsAsynchronously);
    var cardTcs = new TaskCompletionSource<CardDto>(TaskCreationOptions.RunContinuationsAsynchronously);
    var errorTcs = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
    BoardViewState? state = null;

    realtime.EventReceived += (_, evt) =>
    {
        state = BoardStateReducer.Apply(state, evt, registered.User.Id);
        switch (evt)
        {
            case BoardStateEvent:
                stateTcs.TrySetResult(state);
                break;
            case CardCreatedEvent card:
                cardTcs.TrySetResult(card.Card);
                break;
            case RealtimeErrorEvent error:
                errorTcs.TrySetResult($"{error.Code}: {error.Message}");
                break;
        }
    };

    await realtime.ConnectAsync();
    Check("Socket.IO подключён", realtime.State == RealtimeConnectionState.Connected);

    await realtime.JoinBoardAsync(boardId);
    var view = await stateTcs.Task.WaitAsync(TimeSpan.FromSeconds(15));
    Check("board:state получен и применён", view?.Snapshot.Board.Id == boardId,
        $"колонок: {view?.Snapshot.Columns.Count ?? 0}");

    await realtime.CreateCardAsync(columnId, "Realtime card");
    var card = await cardTcs.Task.WaitAsync(TimeSpan.FromSeconds(15));
    Check("card:create → card:created", card.Title == "Realtime card", card.Title);

    if (errorTcs.Task.IsCompleted)
    {
        Check("ошибок сокета нет", false, errorTcs.Task.Result);
    }
    else
    {
        Check("ошибок сокета нет", true);
    }

    await realtime.DisconnectAsync();
    Check("отключение", realtime.State == RealtimeConnectionState.Disconnected);
}
catch (Exception ex)
{
    Check("исключение", false, $"{ex.GetType().Name}: {ex.Message}");
}
finally
{
    if (realtime is not null)
    {
        await realtime.DisposeAsync();
    }

    if (boardId is not null)
    {
        try
        {
            await api.DeleteBoardAsync(boardId);
            Console.WriteLine("[cleanup] доска удалена");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[cleanup] не удалось удалить доску: {ex.Message}");
        }
    }
}

var failed = results.Count(r => r.StartsWith("FAIL"));
Console.WriteLine($"\nИтого: {results.Count - failed}/{results.Count}");
return failed == 0 ? 0 : 1;
