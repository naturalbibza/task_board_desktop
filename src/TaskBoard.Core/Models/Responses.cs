namespace TaskBoard.Core.Models;

public sealed record AuthResponse
{
    public required UserDto User { get; init; }
    public bool EmailVerificationRequired { get; init; }
}

public sealed record HealthResponse
{
    public required string Status { get; init; }
    public string? Service { get; init; }
    public string? ApiVersion { get; init; }
    public bool EmailVerificationRequired { get; init; }
}

public sealed record OkResponse
{
    public bool Ok { get; init; }
    public bool? AlreadyVerified { get; init; }
}

public sealed record UserResponse
{
    public required UserDto User { get; init; }
}

public sealed record UserProfileResponse
{
    public required UserProfileDto User { get; init; }
}

public sealed record BoardsResponse
{
    public IReadOnlyList<BoardDto> Boards { get; init; } = [];
}

public sealed record CreateBoardResponse
{
    public required BoardDto Board { get; init; }
}

public sealed record FavoriteResponse
{
    public required string BoardId { get; init; }
    public bool Favorite { get; init; }
}

public sealed record MembersResponse
{
    public IReadOnlyList<MemberDto> Members { get; init; } = [];
}

public sealed record MemberResponse
{
    public required MemberDto Member { get; init; }
}

public sealed record RemoveMemberResponse
{
    public bool Ok { get; init; }
    public int RevokedInvites { get; init; }
}

public sealed record InvitesResponse
{
    public IReadOnlyList<InviteDto> Invites { get; init; } = [];
}

public sealed record InviteResponse
{
    public required InviteDto Invite { get; init; }
}

public sealed record CreateInviteResponse
{
    public required InviteDto Invite { get; init; }
    public bool EmailSent { get; init; }
}

public sealed record JoinResponse
{
    public required string BoardId { get; init; }
    public required string BoardTitle { get; init; }
}

public sealed record ColumnTemplatesResponse
{
    public IReadOnlyList<ColumnTemplateDto> Templates { get; init; } = [];
}

public sealed record ColumnTemplateResponse
{
    public required ColumnTemplateDto Template { get; init; }
}

public sealed record BoardTemplatesResponse
{
    public IReadOnlyList<BoardTemplateDto> Templates { get; init; } = [];
}

public sealed record BoardTemplateResponse
{
    public required BoardTemplateDto Template { get; init; }
}
