using System.ComponentModel.DataAnnotations;

namespace ApiAggregator.Infrastructure.Auth;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    [Required]
    public string Issuer { get; init; } = "ApiAggregator";

    [Required]
    public string Audience { get; init; } = "ApiAggregator";

    [Required, MinLength(32)]
    public string SigningKey { get; init; } = "";

    [Range(1, 1440)]
    public int ExpiryMinutes { get; init; } = 60;
}