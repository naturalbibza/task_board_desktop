namespace TaskBoard.Core.Models;

public sealed record TemplateCard
{
    public required string Title { get; init; }
    public string? Description { get; init; }
}

public sealed record TemplateColumn
{
    public required string Title { get; init; }
    public IReadOnlyList<TemplateCard> Cards { get; init; } = [];
}

public sealed record ColumnTemplateDto
{
    public required string Id { get; init; }
    public required string Title { get; init; }
    public IReadOnlyList<TemplateCard> Cards { get; init; } = [];
    public bool System { get; init; }
}

public sealed record BoardTemplateDto
{
    public required string Id { get; init; }
    public required string Title { get; init; }
    public IReadOnlyList<TemplateColumn> Columns { get; init; } = [];
    public bool System { get; init; }
}

public sealed record InviteDto
{
    public required string Id { get; init; }
    public required string Token { get; init; }
    public DateTimeOffset ExpiresAt { get; init; }
    public bool Revoked { get; init; }
    public BoardRole Role { get; init; }
    public string? Email { get; init; }
}
