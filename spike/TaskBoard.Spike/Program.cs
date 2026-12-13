// Spike фазы 1: проверяем, что десктопный клиент может:
// 1) зарегистрироваться/войти через HttpClient + CookieContainer;
// 2) работать с REST (me, boards);
// 3) подключиться к Socket.IO с cookie в handshake;
// 4) получить board:state, отправить card:create и получить card:created.
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using SocketIOClient;

const string BaseUrl = "https://bibza.ru";
const string Password = "password123";
var email = $"desktop-spike-{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}@test.dev";
var results = new List<string>();

void Check(string name, bool ok, string? extra = null)
{
    results.Add($"{(ok ? "OK  " : "FAIL")} {name}{(extra is null ? "" : $" — {extra}")}");
    Console.WriteLine(results[^1]);
}

static async Task<T> WithTimeout<T>(Task<T> task, int seconds, string what)
{
    try
    {
        return await task.WaitAsync(TimeSpan.FromSeconds(seconds));
    }
    catch (TimeoutException)
    {
        throw new TimeoutException($"Таймаут {seconds} с: {what}");
    }
}

using var handler = new HttpClientHandler
{
    CookieContainer = new CookieContainer(),
    UseCookies = true,
};
using var http = new HttpClient(handler) { BaseAddress = new Uri(BaseUrl) };

string? boardId = null;
SocketIO? socket = null;

try
{
    // 1. Регистрация. На проде подтверждение email скрыто — аккаунт сразу рабочий.
    var register = await http.PostAsJsonAsync("/api/auth/register", new
    {
        email,
        password = Password,
        name = "Desktop Spike",
    });
    var registerBody = await register.Content.ReadFromJsonAsync<JsonElement>();
    Check("регистрация", register.IsSuccessStatusCode,
        $"HTTP {(int)register.StatusCode}, emailVerified={(registerBody.TryGetProperty("user", out var u) && u.TryGetProperty("emailVerified", out var ev) ? ev.GetBoolean() : false)}");

    var token = handler.CookieContainer.GetCookies(new Uri(BaseUrl))["token"]?.Value;
    Check("cookie token получена", !string.IsNullOrWhiteSpace(token), token is null ? "нет" : "есть");

    // 2. REST с cookie
    var me = await http.GetFromJsonAsync<JsonElement>("/api/auth/me");
    Check("GET /auth/me", me.TryGetProperty("user", out var meUser) && meUser.GetProperty("email").GetString() == email);

    var createBoard = await http.PostAsJsonAsync("/api/boards", new { title = "Desktop spike" });
    var boardBody = await createBoard.Content.ReadFromJsonAsync<JsonElement>();
    boardId = boardBody.GetProperty("board").GetProperty("id").GetString();
    Check("создание доски", createBoard.IsSuccessStatusCode && boardId is not null);

    var snapshot = await http.GetFromJsonAsync<JsonElement>($"/api/boards/{boardId}");
    var columnId = snapshot.GetProperty("columns")[0].GetProperty("id").GetString();
    Check("доска: колонки получены", snapshot.GetProperty("columns").GetArrayLength() > 0);

    // 3. Socket.IO с cookie в handshake
    var options = new SocketIOOptions
    {
        Reconnection = false,
        ExtraHeaders = new Dictionary<string, string>
        {
            ["Cookie"] = $"token={token}",
        },
    };
    socket = new SocketIO(new Uri(BaseUrl), options);

    var stateTcs = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
    var cardTcs = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
    var errorTcs = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);

    socket.On("board:state", ctx =>
    {
        stateTcs.TrySetResult(ctx.GetValue<JsonElement>(0));
        return Task.CompletedTask;
    });
    socket.On("card:created", ctx =>
    {
        cardTcs.TrySetResult(ctx.GetValue<JsonElement>(0));
        return Task.CompletedTask;
    });
    socket.On("ws:error", ctx =>
    {
        errorTcs.TrySetResult(ctx.GetValue<JsonElement>(0).GetProperty("code").GetString() ?? "?");
        return Task.CompletedTask;
    });
    socket.OnError += (_, message) => errorTcs.TrySetResult($"onError: {message}");
    socket.OnDisconnected += (_, reason) => Console.WriteLine($"[socket] disconnected: {reason}");

    await socket.ConnectAsync();
    Check("Socket.IO handshake с cookie", socket.Connected, socket.Connected ? null : "не подключён");

    await socket.EmitAsync("board:join", new object[] { new { boardId } });
    var state = await WithTimeout(stateTcs.Task, 15, "board:state");
    Check("board:join → board:state",
        state.GetProperty("board").GetProperty("id").GetString() == boardId,
        $"колонок: {state.GetProperty("columns").GetArrayLength()}");

    await socket.EmitAsync("card:create", new object[] { new { columnId, title = "Spike card" } });
    var cardEvent = await WithTimeout(cardTcs.Task, 10, "card:created");
    var cardTitle = cardEvent.GetProperty("card").GetProperty("title").GetString();
    Check("card:create → card:created", cardTitle == "Spike card", cardTitle);

    // 4. Повторное подключение новым клиентом с той же cookie
    await socket.DisconnectAsync();
    socket.Dispose();
    socket = null;

    var reconnectStateTcs = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
    var socket2 = new SocketIO(new Uri(BaseUrl), options);
    socket2.On("board:state", ctx =>
    {
        reconnectStateTcs.TrySetResult(ctx.GetValue<JsonElement>(0));
        return Task.CompletedTask;
    });
    await socket2.ConnectAsync();
    await socket2.EmitAsync("board:join", new object[] { new { boardId } });
    var reconnectState = await WithTimeout(reconnectStateTcs.Task, 15, "board:state после реконнекта");
    var cardExists = reconnectState.GetProperty("cards").EnumerateArray()
        .Any(c => c.GetProperty("title").GetString() == "Spike card");
    Check("реконнект: снапшот с карточкой", cardExists);
    socket2.Dispose();
}
catch (Exception ex)
{
    Console.WriteLine($"[исключение] {ex.GetType().Name}: {ex.Message}");
    results.Add($"FAIL исключение: {ex.Message}");
}
finally
{
    // Уборка: удаляем тестовую доску, чтобы не засорять прод.
    if (boardId is not null)
    {
        try
        {
            var del = await http.DeleteAsync($"/api/boards/{boardId}");
            Console.WriteLine($"[cleanup] доска удалена: HTTP {(int)del.StatusCode}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[cleanup] не удалось удалить доску: {ex.Message}");
        }
    }

    socket?.Dispose();
}

var failed = results.Count(r => r.StartsWith("FAIL"));
Console.WriteLine($"\nИтого: {results.Count - failed}/{results.Count}");
return failed == 0 ? 0 : 1;
