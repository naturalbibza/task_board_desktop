using TaskBoard.Core.Models;

namespace TaskBoard.Core.Permissions;

/// <summary>Действия на доске. Совпадают с матрицей веб-версии (shared/src/permissions.ts).</summary>
public enum BoardAction
{
    View,
    EditContent,
    Invite,
    ManageMembers,
    RenameBoard,
    ArchiveBoard,
    DeleteBoard,
    AssignAdmin,
}

/// <summary>
/// Клиентская матрица прав — только для скрытия/блокировки UI.
/// Сервер проверяет права заново на каждом действии.
/// </summary>
public static class BoardPermissions
{
    public static bool Can(BoardRole role, BoardAction action) => role switch
    {
        BoardRole.OWNER => true,
        BoardRole.ADMIN => action is
            BoardAction.View or
            BoardAction.EditContent or
            BoardAction.Invite or
            BoardAction.ManageMembers or
            BoardAction.RenameBoard,
        BoardRole.EDITOR => action is BoardAction.View or BoardAction.EditContent,
        BoardRole.VIEWER => action is BoardAction.View,
        _ => false,
    };
}
