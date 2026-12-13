namespace TaskBoard.Core.Models;

/// <summary>Роль на доске. Значения совпадают с JSON сервера.</summary>
public enum BoardRole
{
    OWNER,
    ADMIN,
    EDITOR,
    VIEWER,
}
