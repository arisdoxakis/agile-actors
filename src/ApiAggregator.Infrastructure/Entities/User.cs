namespace ApiAggregator.Infrastructure.Entities;

public sealed class User
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required string Username { get; init; }
    public string PasswordHash { get; set; } = "";
    public DateTimeOffset CreatedAt { get; init; }
}