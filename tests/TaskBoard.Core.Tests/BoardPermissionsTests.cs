using TaskBoard.Core.Models;
using TaskBoard.Core.Permissions;

namespace TaskBoard.Core.Tests;

public sealed class BoardPermissionsTests
{
    [Fact]
    public void Owner_CanDoEverything()
    {
        Assert.All(
            Enum.GetValues<BoardAction>(),
            action => Assert.True(BoardPermissions.Can(BoardRole.OWNER, action), action.ToString()));
    }

    [Fact]
    public void Admin_CanManageMembersButNotDeleteOrArchive()
    {
        Assert.True(BoardPermissions.Can(BoardRole.ADMIN, BoardAction.View));
        Assert.True(BoardPermissions.Can(BoardRole.ADMIN, BoardAction.EditContent));
        Assert.True(BoardPermissions.Can(BoardRole.ADMIN, BoardAction.Invite));
        Assert.True(BoardPermissions.Can(BoardRole.ADMIN, BoardAction.ManageMembers));
        Assert.True(BoardPermissions.Can(BoardRole.ADMIN, BoardAction.RenameBoard));

        Assert.False(BoardPermissions.Can(BoardRole.ADMIN, BoardAction.ArchiveBoard));
        Assert.False(BoardPermissions.Can(BoardRole.ADMIN, BoardAction.DeleteBoard));
        Assert.False(BoardPermissions.Can(BoardRole.ADMIN, BoardAction.AssignAdmin));
    }

    [Fact]
    public void Editor_CanOnlyViewAndEditContent()
    {
        Assert.True(BoardPermissions.Can(BoardRole.EDITOR, BoardAction.View));
        Assert.True(BoardPermissions.Can(BoardRole.EDITOR, BoardAction.EditContent));

        Assert.False(BoardPermissions.Can(BoardRole.EDITOR, BoardAction.Invite));
        Assert.False(BoardPermissions.Can(BoardRole.EDITOR, BoardAction.ManageMembers));
        Assert.False(BoardPermissions.Can(BoardRole.EDITOR, BoardAction.RenameBoard));
        Assert.False(BoardPermissions.Can(BoardRole.EDITOR, BoardAction.ArchiveBoard));
        Assert.False(BoardPermissions.Can(BoardRole.EDITOR, BoardAction.DeleteBoard));
        Assert.False(BoardPermissions.Can(BoardRole.EDITOR, BoardAction.AssignAdmin));
    }

    [Fact]
    public void Viewer_CanOnlyView()
    {
        Assert.True(BoardPermissions.Can(BoardRole.VIEWER, BoardAction.View));
        Assert.All(
            Enum.GetValues<BoardAction>().Where(a => a != BoardAction.View),
            action => Assert.False(BoardPermissions.Can(BoardRole.VIEWER, action), action.ToString()));
    }
}
