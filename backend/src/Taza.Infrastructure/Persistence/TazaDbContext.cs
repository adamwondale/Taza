using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Taza.Application.Common.Behaviors;
using Taza.Domain.Clients;
using Taza.Domain.Common;
using Taza.Domain.Inventory;
using Taza.Infrastructure.Auth;

namespace Taza.Infrastructure.Persistence;

public sealed class TazaDbContext(DbContextOptions<TazaDbContext> options)
    : IdentityDbContext<TazaUser, IdentityRole<Guid>, Guid>(options), IUnitOfWork
{
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<Client> Clients => Set<Client>();
    public DbSet<Location> Locations => Set<Location>();
    public DbSet<Item> Items => Set<Item>();
    public DbSet<ItemLocation> ItemLocations => Set<ItemLocation>();
    public DbSet<Supplier> Suppliers => Set<Supplier>();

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

        builder.Entity<Client>(client =>
        {
            client.ToTable("clients");
            client.HasKey(x => x.Id);
            client.Property(x => x.Id).ValueGeneratedNever();
            client.Property(x => x.Name).HasMaxLength(256).IsRequired();
            client.Property(x => x.Type).HasConversion<string>().HasMaxLength(32).IsRequired();
            client.Property(x => x.ContactPerson).HasMaxLength(256);
            client.Property(x => x.Phones).HasColumnType("text[]").IsRequired();
            client.Property(x => x.NormalizedPhones).HasColumnType("text[]").IsRequired();
            client.Property(x => x.PhonesSearch).HasMaxLength(1024).IsRequired();
            client.Property(x => x.Telegram).HasMaxLength(128);
            client.Property(x => x.WhatsApp).HasMaxLength(128);
            client.Property(x => x.Email).HasMaxLength(256);
            client.Property(x => x.Address).HasMaxLength(512);
            client.Property(x => x.Tin).HasMaxLength(64);
            client.Property(x => x.CreditLimit).HasPrecision(14, 2);
            client.Property(x => x.Notes).HasMaxLength(2000);
            client.HasIndex(x => x.Name);
            client.HasIndex(x => x.Tin);
        });

        builder.Entity<Location>(location =>
        {
            location.ToTable("locations");
            location.HasKey(x => x.Id);
            location.Property(x => x.Id).ValueGeneratedNever();
            location.Property(x => x.Code).HasMaxLength(32).IsRequired();
            location.Property(x => x.NameEn).HasMaxLength(128).IsRequired();
            location.Property(x => x.NameAm).HasMaxLength(128).IsRequired();
            location.HasIndex(x => x.Code).IsUnique();
        });

        builder.Entity<Item>(item =>
        {
            item.ToTable("items");
            item.HasKey(x => x.Id);
            item.Property(x => x.Id).ValueGeneratedNever();
            item.Property(x => x.Code).HasMaxLength(64).IsRequired();
            item.Property(x => x.NameEn).HasMaxLength(256).IsRequired();
            item.Property(x => x.NameAm).HasMaxLength(256).IsRequired();
            item.Property(x => x.Category).HasMaxLength(64).IsRequired();
            item.Property(x => x.Unit).HasMaxLength(64).IsRequired();
            item.Property(x => x.StandardCost).HasPrecision(14, 2);
            item.HasIndex(x => x.Code).HasDatabaseName("ix_items_code").IsUnique();
            item.HasMany(x => x.Locations)
                .WithOne()
                .HasForeignKey(x => x.ItemId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<ItemLocation>(itemLocation =>
        {
            itemLocation.ToTable("item_locations");
            itemLocation.HasKey(x => x.Id);
            itemLocation.Property(x => x.Id).ValueGeneratedNever();
            itemLocation.Property(x => x.ReorderLevel).HasPrecision(14, 3);
            itemLocation.Property(x => x.OnHand).HasPrecision(14, 3);
            itemLocation.Property(x => x.Reserved).HasPrecision(14, 3);
            itemLocation.HasIndex(x => new { x.ItemId, x.LocationId }).IsUnique();
            itemLocation.HasOne(x => x.Location)
                .WithMany()
                .HasForeignKey(x => x.LocationId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Supplier>(supplier =>
        {
            supplier.ToTable("suppliers");
            supplier.HasKey(x => x.Id);
            supplier.Property(x => x.Id).ValueGeneratedNever();
            supplier.Property(x => x.Name).HasMaxLength(256).IsRequired();
            supplier.Property(x => x.Phone).HasMaxLength(32);
            supplier.Property(x => x.ItemsNote).HasMaxLength(1000);
            supplier.HasIndex(x => x.Name);
        });
    }
}
