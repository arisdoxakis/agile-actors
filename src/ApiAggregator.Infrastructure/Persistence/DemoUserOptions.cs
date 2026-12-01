namespace ApiAggregator.Infrastructure.Persistence;

/// <summary>Demo account seeded on startup so reviewers can get a token immediately.</summary>
public sealed class DemoUserOptions
{
    public const string SectionName = "Auth:DemoUser";

    public string Username { get; init; } = "aris";
    public string Password { get; init; } = "@Ris1245";
}