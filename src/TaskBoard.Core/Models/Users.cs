namespace TaskBoard.Core.Models;

public sealed record UserDto
{
    public required string Id { get; init; }
    public required string Email { get; init; }
    public required string Name { get; init; }
    public bool EmailVerified { get; init; }
}

public sealed record MessengerContact
{
    public required string Type { get; init; }
    public required string Value { get; init; }
}

public sealed record UserProfileDto
{
    public required string Id { get; init; }
    public required string Email { get; init; }
    public required string Name { get; init; }
    public string? Description { get; init; }
    public string? Phone { get; init; }
    public IReadOnlyList<MessengerContact> Messengers { get; init; } = [];
    public DateTimeOffset CreatedAt { get; init; }
}
