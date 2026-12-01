using ApiAggregator.Infrastructure.Auth;
using ApiAggregator.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using System.Text;

namespace ApiAggregator.IntegrationTests;

/// <summary>Runs the real Api in memory. Redis -> memory cache, DB seeding disabled: no Docker needed.</summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development"); // loads the dev JWT key

        // Aspire integrations require connection strings at startup; nothing actually connects.
        builder.UseSetting("ConnectionStrings:cache", "localhost:6379");
        builder.UseSetting("ConnectionStrings:aggregatordb", "Host=localhost;Database=test;Username=test;Password=test");

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IDistributedCache>();
            services.AddDistributedMemoryCache();

            services.Remove(services.Single(d => d.ImplementationType == typeof(DatabaseInitializer)));
        });
    }

    /// <summary>Signs a token with the app's own JwtOptions, exactly like AuthService does.</summary>
    public string CreateToken()
    {
        var jwt = Services.GetRequiredService<IOptions<JwtOptions>>().Value;

        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = jwt.Issuer,
            Audience = jwt.Audience,
            Expires = DateTime.UtcNow.AddMinutes(5),
            Claims = new Dictionary<string, object> { [JwtRegisteredClaimNames.Sub] = "test-user" },
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SigningKey)), SecurityAlgorithms.HmacSha256)
        });
    }
}