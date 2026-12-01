using ApiAggregator.Infrastructure.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ApiAggregator.Infrastructure.Persistence;

public sealed class DatabaseInitializer(IServiceScopeFactory scopeFactory, IOptions<DemoUserOptions> demoUser, TimeProvider timeProvider, ILogger<DatabaseInitializer> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        // Hosted services are singletons; DbContext is scoped -> create a scope.
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>();

        await db.Database.EnsureCreatedAsync(cancellationToken);

        var username = demoUser.Value.Username.Trim().ToLowerInvariant();
        if (await db.Users.AnyAsync(u => u.Username == username, cancellationToken))
            return;

        var user = new User { Username = username, CreatedAt = timeProvider.GetUtcNow() };
        user.PasswordHash = hasher.HashPassword(user, demoUser.Value.Password);

        db.Users.Add(user);
        await db.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Seeded demo user '{Username}'", username);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}