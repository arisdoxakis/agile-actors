using ApiAggregator.Infrastructure.Entities;
using Microsoft.EntityFrameworkCore;

namespace ApiAggregator.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>(user =>
        {
            user.ToTable("users");
            user.HasKey(u => u.Id);

            user.Property(u => u.Username).HasMaxLength(100).IsRequired();
            user.HasIndex(u => u.Username).IsUnique();

            user.Property(u => u.PasswordHash).HasMaxLength(500).IsRequired();
        });
    }
}