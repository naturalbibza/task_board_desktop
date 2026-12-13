namespace TaskBoard.Core;

/// <summary>Проверка совместимости версии API с ожидаемой десктопом.</summary>
public static class ApiVersionPolicy
{
    public static bool IsCompatible(string? apiVersion)
        => Version.TryParse(apiVersion, out var version) && version.Major == 2;
}
