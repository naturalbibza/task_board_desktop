namespace TaskBoard.Core.Models;

public sealed record BoardDto
{
    public required string Id { get; init; }
    public required string Title { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; init; }
    public BoardRole Role { get; init; }
    public DateTimeOffset? ArchivedAt { get; init; }
    public bool Favorite { get; init; }
}

public sealed record ColumnDto
{
    public required string Id { get; init; }
    public required string BoardId { get; init; }
    public required string Title { get; init; }
    public double Position { get; init; }
}

public sealed record CardDto
{
    public required string Id { get; init; }
    public required string ColumnId { get; init; }
    public required string Title { get; init; }
    public string? Description { get; init; }
    public double Position { get; init; }
    public required string AuthorId { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; init; }
}

public sealed record MemberDto
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string Email { get; init; }
    public BoardRole Role { get; init; }
    public string? Description { get; init; }
    public string? Phone { get; init; }
    public IReadOnlyList<MessengerContact> Messengers { get; init; } = [];
}

public sealed record BoardSnapshot
{
    public required BoardDto Board { get; init; }
    public IReadOnlyList<ColumnDto> Columns { get; init; } = [];
    public IReadOnlyList<CardDto> Cards { get; init; } = [];
    public IReadOnlyList<MemberDto> Members { get; init; } = [];
}
