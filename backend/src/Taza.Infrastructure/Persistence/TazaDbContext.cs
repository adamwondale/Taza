using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Taza.Application.Common.Behaviors;
using Taza.Domain.Common;
using Taza.Infrastructure.Auth;

namespace Taza.Infrastructure.Persistence;

public sealed class TazaDbContext(DbContextOptions<TazaDbContext> options)
    : IdentityDbContext<TazaUser, IdentityRole<Guid>, Guid>(options), IUnitOfWork
{
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    public async Task<T> WithTransactionAsync<T>(
        Func<CancellationToken, Task<T>> action,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await Database.BeginTransactionAsync(cancellationToken);
        var result = await action(cancellationToken);
        if (result is not Result { IsSuccess: false })
        {
            await transaction.CommitAsync(CancellationToken.None);
        }

        return result;
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<IdentityRole<Guid>>().ToTable("asp_net_roles");
        builder.Entity<IdentityRoleClaim<Guid>>().ToTable("asp_net_role_claims");
        builder.Entity<IdentityUserClaim<Guid>>().ToTable("asp_net_user_claims");
        builder.Entity<IdentityUserLogin<Guid>>().ToTable("asp_net_user_logins");
        builder.Entity<IdentityUserRole<Guid>>().ToTable("asp_net_user_roles");
        builder.Entity<IdentityUserToken<Guid>>().ToTable("asp_net_user_tokens");
        builder.Entity<TazaUser>().ToTable("asp_net_users");

        builder.Entity<TazaUser>(user =>
        {
            user.Property(x => x.Name).HasMaxLength(256);
            user.Property(x => x.PhoneNumber).HasMaxLength(50);
            user.Property(x => x.NormalizedPhoneNumber).HasMaxLength(15);
            user.Property(x => x.Role).HasConversion<string>().HasMaxLength(32);
            user.Property(x => x.Language).HasMaxLength(2);
            user.Property(x => x.CalendarPref).HasMaxLength(16);
            user.Property(x => x.SecurityStamp).IsRequired();
            user.HasIndex(x => x.NormalizedUserName).HasDatabaseName(UserRepository.UsernameIndex).IsUnique();
            user.HasIndex(x => x.NormalizedPhoneNumber).HasDatabaseName(UserRepository.PhoneIndex).IsUnique();
        });

        builder.Entity<RefreshToken>(token =>
        {
            token.Property(x => x.TokenHash).HasMaxLength(64);
            token.Property(x => x.SecurityStamp).HasMaxLength(64);
            token.HasIndex(x => x.TokenHash).IsUnique();
            token.HasOne<TazaUser>().WithMany().HasForeignKey(x => x.UserId);
        });
    }
}
