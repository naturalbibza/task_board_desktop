namespace TaskBoard.Core.Api;

/// <summary>Ошибка API с кодом из ответа сервера (`error.code`).</summary>
public sealed class ApiException : Exception
{
    public ApiException(int statusCode, string code, string message)
        : base(message)
    {
        StatusCode = statusCode;
        Code = code;
    }

    public int StatusCode { get; }

    public string Code { get; }
}
