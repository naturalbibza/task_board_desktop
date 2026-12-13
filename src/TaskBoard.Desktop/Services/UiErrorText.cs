using System.Net.Http;
using TaskBoard.Core.Api;

namespace TaskBoard.Desktop.Services;

/// <summary>Переводит технические ошибки в понятный пользователю текст.</summary>
public static class UiErrorText
{
    public static string From(Exception exception) => exception switch
    {
        ApiException apiException => apiException.Message,
        HttpRequestException => "Не удалось связаться с сервером. Проверьте интернет и адрес сервера.",
        TaskCanceledException => "Сервер не ответил вовремя. Попробуйте ещё раз.",
        OperationCanceledException => "Операция отменена.",
        _ => "Что-то пошло не так. Попробуйте ещё раз.",
    };
}
