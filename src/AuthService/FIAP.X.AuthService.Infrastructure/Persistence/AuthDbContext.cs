using FIAP.X.AuthService.Domain.Entities;
using FIAP.X.AuthService.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace FIAP.X.AuthService.Infrastructure.Persistence;

public sealed class AuthDbContext(DbContextOptions<AuthDbContext> options) : DbContext(options)
{
    public const string EmailIndex = "ux_users_email";

    public DbSet<UserEntity> Users => Set<UserEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var user = modelBuilder.Entity<UserEntity>();
        user.ToTable("users");
        user.HasKey(entity => entity.Id);
        user.Property(entity => entity.Id).ValueGeneratedNever();
        user.Property(entity => entity.Email).HasMaxLength(User.MaxEmailLength).IsRequired();
        user.Property(entity => entity.PasswordHash).IsRequired();
        user.HasIndex(entity => entity.Email).IsUnique().HasDatabaseName(EmailIndex);
    }
}