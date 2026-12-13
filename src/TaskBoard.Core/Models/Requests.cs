namespace TaskBoard.Core.Models;

public sealed record RegisterRequest(string Email, string Password, string? Name = null);

public sealed record LoginRequest(string Email, string Password);

public sealed record UpdateProfileRequest(
    string? Name,
    string? Description,
    string? Phone,
    IReadOnlyList<MessengerContact>? Messengers);

public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);

public sealed record CreateBoardRequest(string Title, string? TemplateId = null);

public sealed record RenameBoardRequest(string Title);

public sealed record FavoriteRequest(bool Favorite);

public sealed record UpdateMemberRequest(BoardRole Role);

public sealed record CreateInviteRequest(BoardRole? Role = null, string? Email = null);

public sealed record SaveColumnTemplateRequest(string ColumnId, string? Title = null);

public sealed record SaveBoardTemplateRequest(string BoardId, string? Title = null);

public sealed record VerifyEmailRequest(string Token);
