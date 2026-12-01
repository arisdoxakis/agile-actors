namespace ApiAggregator.Application.Models;

public sealed record AuthToken(string AccessToken, string TokenType, DateTimeOffset ExpiresAt);