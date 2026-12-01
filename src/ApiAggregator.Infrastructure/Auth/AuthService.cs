using System.Text;
using ApiAggregator.Application.Abstractions;
using ApiAggregator.Application.Models;
using ApiAggregator.Infrastructure.Persistence;
using ApiAggregator.Infrastructure.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace ApiAggregator.Infrastructure.Auth;

public sealed class AuthService(AppDbContext db, IPasswordHasher<User> passwordHasher, IOptions<JwtOptions> jwtOptions, TimeProvider timeProvider) : IAuthService
{
    // Thread-safe and reusable: one instance for the whole app.
    private static readonly JsonWebTokenHandler TokenHandler = new();

    public async Task<AuthToken?> LoginAsync(string username, string password, CancellationToken cancellationToken)
    {
        var normalized = username.Trim().ToLowerInvariant();

        var user = await db.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(u => u.Username == normalized, cancellationToken);

        if (user is null)
            return null;

        var result = passwordHasher.VerifyHashedPassword(user, user.PasswordHash, password);
        if (result == PasswordVerificationResult.Failed)
            return null;

        return CreateToken(user);
    }

    private AuthToken CreateToken(User user)
    {
        var options = jwtOptions.Value;
        var now = timeProvider.GetUtcNow();
        var expiresAt = now.AddMinutes(options.ExpiryMinutes);

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = options.Issuer,
            Audience = options.Audience,
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expiresAt.UtcDateTime,
            Claims = new Dictionary<string, object>
            {
                [JwtRegisteredClaimNames.Sub] = user.Id.ToString(),
                [JwtRegisteredClaimNames.UniqueName] = user.Username,
                [JwtRegisteredClaimNames.Jti] = Guid.NewGuid().ToString()
            },
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(options.SigningKey)),
                SecurityAlgorithms.HmacSha256)
        };

        return new AuthToken(TokenHandler.CreateToken(descriptor), "Bearer", expiresAt);
    }
}