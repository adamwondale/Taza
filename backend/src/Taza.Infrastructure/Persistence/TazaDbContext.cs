using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Taza.Application.Common.Behaviors;
using Taza.Domain.Audit;
using Taza.Domain.Billing;
using Taza.Domain.Clients;
using Taza.Domain.Common;
using Taza.Domain.Files;
using Taza.Domain.Inventory;
using Taza.Domain.Notifications;
using Taza.Domain.Orders;
using Taza.Infrastructure.Auth;

namespace Taza.Infrastructure.Persistence;

public sealed class TazaDbContext(DbContextOptions<TazaDbContext> options)
    : IdentityDbContext<TazaUser, IdentityRole<Guid>, Guid>(options), IUnitOfWork
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<Client> Clients => Set<Client>();
    public DbSet<Location> Locations => Set<Location>();
    public DbSet<Item> Items => Set<Item>();
    public DbSet<ItemLocation> ItemLocations => Set<ItemLocation>();
    public DbSet<Supplier> Suppliers => Set<Supplier>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderLine> OrderLines => Set<OrderLine>();
    public DbSet<OrderStatusHistory> OrderStatusHistories => Set<OrderStatusHistory>();
    public DbSet<StoredFile> StoredFiles => Set<StoredFile>();
    public DbSet<Proof> Proofs => Set<Proof>();
    public DbSet<ApprovalLog> ApprovalLogs => Set<ApprovalLog>();
    public DbSet<StockMovement> StockMovements => Set<StockMovement>();
    public DbSet<DamageRequest> DamageRequests => Set<DamageRequest>();
    public DbSet<StockTransfer> StockTransfers => Set<StockTransfer>();
    public DbSet<StockCount> StockCounts => Set<StockCount>();
    public DbSet<StockCountLine> StockCountLines => Set<StockCountLine>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<NotificationOutbox> NotificationOutbox => Set<NotificationOutbox>();
    public DbSet<TelegramLinkToken> TelegramLinkTokens => Set<TelegramLinkToken>();
    public DbSet<MaterialRequirement> MaterialRequirements => Set<MaterialRequirement>();
    public DbSet<ClientMaterialReceipt> ClientMaterialReceipts => Set<ClientMaterialReceipt>();
    public DbSet<ProductionTicket> ProductionTickets => Set<ProductionTicket>();
    public DbSet<ProductionOutput> ProductionOutputs => Set<ProductionOutput>();
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<ChequeEvent> ChequeEvents => Set<ChequeEvent>();
    public DbSet<CreditAuthorization> CreditAuthorizations => Set<CreditAuthorization>();
    public DbSet<RefundDecision> RefundDecisions => Set<RefundDecision>();
    public DbSet<Delivery> Deliveries => Set<Delivery>();
    public DbSet<DeliveryLine> DeliveryLines => Set<DeliveryLine>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<OrderLink> OrderLinks => Set<OrderLink>();

    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            return await base.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            throw new ConcurrencyConflictException("A concurrency conflict occurred while saving changes.", ex);
        }
    }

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
            user.Property(x => x.NotificationMutedTypes).HasColumnType("text[]").HasDefaultValueSql("'{}'::text[]");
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

        var specificationsComparer = new ValueComparer<OrderSpecifications>(
            (a, b) => SpecificationsEquals(a, b),
            v => SpecificationsHash(v),
            v => new OrderSpecifications(
                v.Description,
                v.AttachmentIds == null ? null : v.AttachmentIds.ToArray()));

        var guidListComparer = new ValueComparer<List<Guid>>(
            (a, b) => GuidListEquals(a, b),
            v => GuidListHash(v),
            v => v.ToList());

        var sizeBreakdownComparer = new ValueComparer<IReadOnlyDictionary<string, decimal>?>(
            (a, b) => SizeBreakdownEquals(a, b),
            v => SizeBreakdownHash(v),
            v => v == null ? null : new Dictionary<string, decimal>(v, StringComparer.Ordinal));

        builder.Entity<Order>(order =>
        {
            order.ToTable("orders");
            order.HasKey(x => x.Id);
            order.Property(x => x.Id).ValueGeneratedNever();
            order.Property(x => x.OrderNo).HasMaxLength(32).IsRequired();
            order.Property(x => x.Category).HasConversion<string>().HasMaxLength(32).IsRequired();
            order.Property(x => x.Title).HasMaxLength(256).IsRequired();
            order.Property(x => x.Specifications)
                .HasConversion(
                    v => JsonSerializer.Serialize(v, JsonOptions),
                    v => JsonSerializer.Deserialize<OrderSpecifications>(v, JsonOptions) ?? new OrderSpecifications(),
                    specificationsComparer)
                .HasColumnType("jsonb")
                .IsRequired();
            order.Property(x => x.Priority).HasConversion<string>().HasMaxLength(32).IsRequired();
            order.Property(x => x.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
            order.Property(x => x.PreviousStatus).HasConversion<string>().HasMaxLength(32);
            order.Property(x => x.MaterialStatus).HasConversion<string>().HasMaxLength(32).IsRequired();
            order.Property(x => x.PaymentTerms).HasConversion<string>().HasMaxLength(32).IsRequired();
            order.Property(x => x.DepositGate).HasConversion<string>().HasMaxLength(32).IsRequired();
            order.Property(x => x.PaymentStatus).HasConversion<string>().HasMaxLength(32).IsRequired();
            order.Property(x => x.Subtotal).HasPrecision(14, 2);
            order.Property(x => x.Discount).HasPrecision(14, 2);
            order.Property(x => x.TotalAmount).HasPrecision(14, 2);
            order.Property(x => x.RowVersion).IsConcurrencyToken().IsRequired();

            order.HasIndex(x => x.OrderNo).HasDatabaseName("ix_orders_order_no").IsUnique();
            order.HasIndex(x => x.ClientId);
            order.HasIndex(x => new { x.Status, x.Deadline });

            order.HasOne<Client>()
                .WithMany()
                .HasForeignKey(x => x.ClientId)
                .OnDelete(DeleteBehavior.Restrict);

            order.HasMany(x => x.Lines)
                .WithOne()
                .HasForeignKey(x => x.OrderId)
                .OnDelete(DeleteBehavior.Cascade);

            order.HasMany(x => x.History)
                .WithOne()
                .HasForeignKey(x => x.OrderId)
                .OnDelete(DeleteBehavior.Cascade);

            order.HasMany(x => x.Proofs)
                .WithOne()
                .HasForeignKey(x => x.OrderId)
                .OnDelete(DeleteBehavior.Cascade);

            order.HasMany(x => x.ApprovalLogs)
                .WithOne()
                .HasForeignKey(x => x.OrderId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<OrderLine>(line =>
        {
            line.ToTable("order_lines");
            line.HasKey(x => x.Id);
            line.Property(x => x.Id).ValueGeneratedNever();
            line.Property(x => x.Kind).HasConversion<string>().HasMaxLength(32).IsRequired();
            line.Property(x => x.Description).HasMaxLength(512).IsRequired();
            line.Property(x => x.Quantity).HasPrecision(14, 3);
            line.Property(x => x.Unit).HasMaxLength(64).IsRequired();
            line.Property(x => x.SizeBreakdown)
                .HasConversion(
                    v => v == null ? null : JsonSerializer.Serialize(v, JsonOptions),
                    v => string.IsNullOrWhiteSpace(v)
                        ? null
                        : JsonSerializer.Deserialize<Dictionary<string, decimal>>(v, JsonOptions),
                    sizeBreakdownComparer)
                .HasColumnType("jsonb");
            line.Property(x => x.UnitPrice).HasPrecision(14, 2);
            line.Property(x => x.LineTotal).HasPrecision(14, 2);
            line.HasIndex(x => new { x.OrderId, x.LineNo }).IsUnique();
        });

        builder.Entity<OrderStatusHistory>(history =>
        {
            history.ToTable("order_status_histories");
            history.HasKey(x => x.Id);
            history.Property(x => x.Id).ValueGeneratedNever();
            history.Property(x => x.FromStatus).HasConversion<string>().HasMaxLength(32);
            history.Property(x => x.ToStatus).HasConversion<string>().HasMaxLength(32).IsRequired();
            history.Property(x => x.Action).HasMaxLength(64).IsRequired();
            history.Property(x => x.Note).HasMaxLength(2000);
            history.HasIndex(x => new { x.OrderId, x.At });
        });

        builder.Entity<StoredFile>(file =>
        {
            file.ToTable("stored_files");
            file.HasKey(x => x.Id);
            file.Property(x => x.Id).ValueGeneratedNever();
            file.Property(x => x.OriginalName).HasMaxLength(512).IsRequired();
            file.Property(x => x.MimeType).HasMaxLength(128).IsRequired();
            file.Property(x => x.ObjectKey).HasMaxLength(512).IsRequired();
            file.Property(x => x.ThumbnailObjectKey).HasMaxLength(512);
            file.HasIndex(x => x.ObjectKey).IsUnique();
            file.HasIndex(x => x.OrderId);
            file.HasOne<Order>()
                .WithMany()
                .HasForeignKey(x => x.OrderId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<Proof>(proof =>
        {
            proof.ToTable("proofs");
            proof.HasKey(x => x.Id);
            proof.Property(x => x.Id).ValueGeneratedNever();
            proof.Property(x => x.FileIds)
                .HasConversion(
                    v => JsonSerializer.Serialize(v, JsonOptions),
                    v => string.IsNullOrWhiteSpace(v)
                        ? new List<Guid>()
                        : JsonSerializer.Deserialize<List<Guid>>(v, JsonOptions) ?? new List<Guid>(),
                    guidListComparer)
                .HasColumnType("jsonb")
                .IsRequired();
            proof.HasIndex(x => new { x.OrderId, x.Version }).IsUnique();
        });

        builder.Entity<ApprovalLog>(log =>
        {
            log.ToTable("approval_logs");
            log.HasKey(x => x.Id);
            log.Property(x => x.Id).ValueGeneratedNever();
            log.Property(x => x.Gate).HasConversion<string>().HasMaxLength(32).IsRequired();
            log.Property(x => x.SharedChannel).HasConversion<string>().HasMaxLength(32);
            log.Property(x => x.Decision).HasConversion<string>().HasMaxLength(32);
            log.Property(x => x.ClientContact).HasMaxLength(256);
            log.Property(x => x.Notes).HasMaxLength(2000);
            log.HasIndex(x => new { x.OrderId, x.At });
        });

        builder.Entity<StockMovement>(movement =>
        {
            movement.ToTable("stock_movements");
            movement.HasKey(x => x.Id);
            movement.Property(x => x.Id).ValueGeneratedNever();
            movement.Property(x => x.Type).HasConversion<string>().HasMaxLength(32).IsRequired();
            movement.Property(x => x.Quantity).HasPrecision(14, 3);
            movement.Property(x => x.UnitCost).HasPrecision(14, 2);
            movement.Property(x => x.Reference).HasMaxLength(128);
            movement.Property(x => x.Reason).HasMaxLength(1000);
            movement.HasIndex(x => new { x.ItemId, x.LocationId, x.At });
            movement.HasIndex(x => x.At);
            movement.HasOne<Item>()
                .WithMany()
                .HasForeignKey(x => x.ItemId)
                .OnDelete(DeleteBehavior.Restrict);
            movement.HasOne<Location>()
                .WithMany()
                .HasForeignKey(x => x.LocationId)
                .OnDelete(DeleteBehavior.Restrict);
            movement.HasOne<Supplier>()
                .WithMany()
                .HasForeignKey(x => x.SupplierId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<DamageRequest>(damage =>
        {
            damage.ToTable("damage_requests");
            damage.HasKey(x => x.Id);
            damage.Property(x => x.Id).ValueGeneratedNever();
            damage.Property(x => x.Quantity).HasPrecision(14, 3);
            damage.Property(x => x.Reason).HasMaxLength(1000).IsRequired();
            damage.Property(x => x.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
            damage.Property(x => x.DecisionNote).HasMaxLength(1000);
            damage.HasIndex(x => new { x.Status, x.RequestedAt });
            damage.HasOne<Item>()
                .WithMany()
                .HasForeignKey(x => x.ItemId)
                .OnDelete(DeleteBehavior.Restrict);
            damage.HasOne<Location>()
                .WithMany()
                .HasForeignKey(x => x.LocationId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<StockTransfer>(transfer =>
        {
            transfer.ToTable("stock_transfers");
            transfer.HasKey(x => x.Id);
            transfer.Property(x => x.Id).ValueGeneratedNever();
            transfer.Property(x => x.Quantity).HasPrecision(14, 3);
            transfer.Property(x => x.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
            transfer.HasIndex(x => new { x.Status, x.CreatedAt });
            transfer.HasOne<Item>()
                .WithMany()
                .HasForeignKey(x => x.ItemId)
                .OnDelete(DeleteBehavior.Restrict);
            transfer.HasOne<Location>()
                .WithMany()
                .HasForeignKey(x => x.FromLocationId)
                .OnDelete(DeleteBehavior.Restrict);
            transfer.HasOne<Location>()
                .WithMany()
                .HasForeignKey(x => x.ToLocationId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<StockCount>(count =>
        {
            count.ToTable("stock_counts");
            count.HasKey(x => x.Id);
            count.Property(x => x.Id).ValueGeneratedNever();
            count.HasIndex(x => new { x.LocationId, x.At });
            count.HasOne<Location>()
                .WithMany()
                .HasForeignKey(x => x.LocationId)
                .OnDelete(DeleteBehavior.Restrict);
            count.HasMany(x => x.Lines)
                .WithOne()
                .HasForeignKey(x => x.StockCountId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<StockCountLine>(line =>
        {
            line.ToTable("stock_count_lines");
            line.HasKey(x => x.Id);
            line.Property(x => x.Id).ValueGeneratedNever();
            line.Property(x => x.SystemQty).HasPrecision(14, 3);
            line.Property(x => x.CountedQty).HasPrecision(14, 3);
            line.Property(x => x.Variance).HasPrecision(14, 3);
            line.Property(x => x.Reason).HasMaxLength(1000);
            line.HasIndex(x => new { x.StockCountId, x.ItemId });
            line.HasOne<Item>()
                .WithMany()
                .HasForeignKey(x => x.ItemId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Notification>(notification =>
        {
            notification.ToTable("notifications");
            notification.HasKey(x => x.Id);
            notification.Property(x => x.Id).ValueGeneratedNever();
            notification.Property(x => x.Type).HasMaxLength(64).IsRequired();
            notification.Property(x => x.Title).HasMaxLength(256).IsRequired();
            notification.Property(x => x.Body).HasMaxLength(2000).IsRequired();
            notification.Property(x => x.EntityType).HasMaxLength(64);
            notification.HasIndex(x => new { x.UserId, x.IsRead, x.CreatedAt });
        });

        builder.Entity<NotificationOutbox>(entry =>
        {
            entry.ToTable("notification_outbox");
            entry.HasKey(x => x.Id);
            entry.Property(x => x.Id).ValueGeneratedNever();
            entry.Property(x => x.EventType).HasMaxLength(64).IsRequired();
            entry.Property(x => x.Channel).HasMaxLength(32).IsRequired();
            entry.Property(x => x.Title).HasMaxLength(256).IsRequired();
            entry.Property(x => x.Body).HasMaxLength(2000).IsRequired();
            entry.Property(x => x.EntityType).HasMaxLength(64);
            entry.Property(x => x.DedupeKey).HasMaxLength(256);
            entry.Property(x => x.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
            entry.Property(x => x.LastError).HasMaxLength(2000);
            entry.HasIndex(x => new { x.Status, x.NextAttemptAt });
            entry.HasIndex(x => x.DedupeKey)
                .IsUnique()
                .HasFilter("dedupe_key IS NOT NULL");
            entry.HasOne<TazaUser>()
                .WithMany()
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<TelegramLinkToken>(token =>
        {
            token.ToTable("telegram_link_tokens");
            token.HasKey(x => x.Id);
            token.Property(x => x.Id).ValueGeneratedNever();
            token.Property(x => x.TokenHash).HasMaxLength(64).IsRequired();
            token.HasIndex(x => x.TokenHash).IsUnique();
            token.HasIndex(x => new { x.UserId, x.ConsumedAt });
            token.HasOne<TazaUser>()
                .WithMany()
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<MaterialRequirement>(req =>
        {
            req.ToTable("material_requirements");
            req.HasKey(x => x.Id);
            req.Property(x => x.Id).ValueGeneratedNever();
            req.Property(x => x.Description).HasMaxLength(MaterialRequirement.DescriptionMaxLength).IsRequired();
            req.Property(x => x.Unit).HasMaxLength(MaterialRequirement.UnitMaxLength).IsRequired();
            req.Property(x => x.Quantity).HasPrecision(14, 3);
            req.Property(x => x.ReservedQty).HasPrecision(14, 3);
            req.Property(x => x.IssuedQty).HasPrecision(14, 3);
            req.Property(x => x.ReturnedQty).HasPrecision(14, 3);
            req.Property(x => x.Source).HasConversion<string>().HasMaxLength(32);
            req.Property(x => x.Stage).HasConversion<string>().HasMaxLength(32);
            req.Ignore(x => x.ReceivedQty);
            req.Ignore(x => x.IsFullyReceived);
            req.HasIndex(x => x.OrderId);
            req.HasIndex(x => new { x.ItemId, x.LocationId, x.Source });
            req.HasOne<Order>()
                .WithMany()
                .HasForeignKey(x => x.OrderId)
                .OnDelete(DeleteBehavior.Cascade);
            req.HasOne<Item>()
                .WithMany()
                .HasForeignKey(x => x.ItemId)
                .OnDelete(DeleteBehavior.Restrict);
            req.HasOne<Location>()
                .WithMany()
                .HasForeignKey(x => x.LocationId)
                .OnDelete(DeleteBehavior.Restrict);
            req.HasMany(x => x.Receipts)
                .WithOne()
                .HasForeignKey(x => x.MaterialRequirementId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<ClientMaterialReceipt>(receipt =>
        {
            receipt.ToTable("client_material_receipts");
            receipt.HasKey(x => x.Id);
            receipt.Property(x => x.Id).ValueGeneratedNever();
            receipt.Property(x => x.QtyReceived).HasPrecision(14, 3);
            receipt.Property(x => x.ConditionNote).HasMaxLength(ClientMaterialReceipt.ConditionNoteMaxLength);
            receipt.HasIndex(x => x.MaterialRequirementId);
        });

        builder.Entity<ProductionTicket>(ticket =>
        {
            ticket.ToTable("production_tickets");
            ticket.HasKey(x => x.Id);
            ticket.Property(x => x.Id).ValueGeneratedNever();
            ticket.Property(x => x.Type).HasConversion<string>().HasMaxLength(32).IsRequired();
            ticket.Property(x => x.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
            ticket.Property(x => x.TargetQty).HasPrecision(14, 3);
            ticket.Property(x => x.PauseReason).HasMaxLength(ProductionTicket.PauseReasonMaxLength);
            ticket.Property(x => x.Notes).HasMaxLength(ProductionTicket.NotesMaxLength);
            ticket.Property(x => x.AssignedUserIds)
                .HasConversion(
                    v => JsonSerializer.Serialize(v, JsonOptions),
                    v => string.IsNullOrWhiteSpace(v)
                        ? new List<Guid>()
                        : JsonSerializer.Deserialize<List<Guid>>(v, JsonOptions) ?? new List<Guid>())
                .Metadata.SetValueComparer(guidListComparer);
            ticket.Property(x => x.AssignedUserIds).HasColumnType("jsonb");
            ticket.Property(x => x.PhotoFileIds)
                .HasConversion(
                    v => JsonSerializer.Serialize(v, JsonOptions),
                    v => string.IsNullOrWhiteSpace(v)
                        ? new List<Guid>()
                        : JsonSerializer.Deserialize<List<Guid>>(v, JsonOptions) ?? new List<Guid>())
                .Metadata.SetValueComparer(guidListComparer);
            ticket.Property(x => x.PhotoFileIds).HasColumnType("jsonb");
            ticket.Property(x => x.RowVersion).IsConcurrencyToken();
            ticket.HasIndex(x => new { x.Floor, x.Status });
            ticket.HasIndex(x => x.OrderId);
            ticket.HasOne<Order>()
                .WithMany()
                .HasForeignKey(x => x.OrderId)
                .OnDelete(DeleteBehavior.Cascade);
            ticket.HasOne<OrderLine>()
                .WithMany()
                .HasForeignKey(x => x.OrderLineId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<ProductionOutput>(output =>
        {
            output.ToTable("production_outputs");
            output.HasKey(x => x.Id);
            output.Property(x => x.Id).ValueGeneratedNever();
            output.Property(x => x.GoodQty).HasPrecision(18, 3);
            output.Property(x => x.WasteQty).HasPrecision(18, 3);
            output.Property(x => x.Size).HasMaxLength(ProductionOutput.SizeMaxLength);
            output.Property(x => x.Notes).HasMaxLength(ProductionOutput.NotesMaxLength);
            output.HasIndex(x => new { x.TicketId, x.Size });
            output.HasOne<ProductionTicket>()
                .WithMany()
                .HasForeignKey(x => x.TicketId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Invoice>(invoice =>
        {
            invoice.ToTable("invoices");
            invoice.HasKey(x => x.Id);
            invoice.Property(x => x.Id).ValueGeneratedNever();
            invoice.Property(x => x.Type).HasConversion<string>().HasMaxLength(32);
            invoice.Property(x => x.Amount).HasPrecision(14, 2);
            invoice.Property(x => x.VatAmount).HasPrecision(14, 2);
            invoice.Property(x => x.WithholdingAmount).HasPrecision(14, 2);
            invoice.Property(x => x.FiscalReceiptNo).HasMaxLength(100);
            invoice.HasIndex(x => x.OrderId);
            invoice.HasIndex(x => x.OrderId)
                .IsUnique()
                .HasFilter("type = 'Final'")
                .HasDatabaseName("ix_invoices_order_id_final_unique");
            invoice.HasOne<Order>()
                .WithMany()
                .HasForeignKey(x => x.OrderId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Payment>(payment =>
        {
            payment.ToTable("payments");
            payment.HasKey(x => x.Id);
            payment.Property(x => x.Id).ValueGeneratedNever();
            payment.Property(x => x.Amount).HasPrecision(14, 2);
            payment.Property(x => x.Method).HasConversion<string>().HasMaxLength(32);
            payment.Property(x => x.Reference).HasMaxLength(120);
            payment.Property(x => x.BankName).HasMaxLength(120);
            payment.Property(x => x.ChequeNo).HasMaxLength(80);
            payment.Property(x => x.Reason).HasMaxLength(500);
            payment.HasIndex(x => new { x.OrderId, x.CreatedAt });
            payment.HasOne<Order>()
                .WithMany()
                .HasForeignKey(x => x.OrderId)
                .OnDelete(DeleteBehavior.Restrict);
            payment.HasOne<Payment>()
                .WithMany()
                .HasForeignKey(x => x.ReversalOfPaymentId)
                .OnDelete(DeleteBehavior.Restrict);
            payment.HasMany(x => x.ChequeEvents)
                .WithOne()
                .HasForeignKey(x => x.PaymentId)
                .OnDelete(DeleteBehavior.Restrict);
            payment.Navigation(x => x.ChequeEvents)
                .UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        builder.Entity<ChequeEvent>(chequeEvent =>
        {
            chequeEvent.ToTable("cheque_events");
            chequeEvent.HasKey(x => x.Id);
            chequeEvent.Property(x => x.Id).ValueGeneratedNever();
            chequeEvent.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
            chequeEvent.Property(x => x.Reason).HasMaxLength(500);
            chequeEvent.HasIndex(x => new { x.PaymentId, x.RecordedAt });
        });

        builder.Entity<CreditAuthorization>(credit =>
        {
            credit.ToTable("credit_authorizations");
            credit.HasKey(x => x.Id);
            credit.Property(x => x.Id).ValueGeneratedNever();
            credit.Property(x => x.Amount).HasPrecision(14, 2);
            credit.Property(x => x.Note).HasMaxLength(500);
            credit.HasIndex(x => x.OrderId).IsUnique();
            credit.HasOne<Order>()
                .WithMany()
                .HasForeignKey(x => x.OrderId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<RefundDecision>(refund =>
        {
            refund.ToTable("refund_decisions");
            refund.HasKey(x => x.Id);
            refund.Property(x => x.Id).ValueGeneratedNever();
            refund.Property(x => x.Decision).HasConversion<string>().HasMaxLength(32);
            refund.Property(x => x.Reason).HasMaxLength(500);
            refund.HasIndex(x => x.OrderId).IsUnique();
            refund.HasOne<Order>()
                .WithMany()
                .HasForeignKey(x => x.OrderId)
                .OnDelete(DeleteBehavior.Restrict);
            refund.HasOne<Payment>()
                .WithMany()
                .HasForeignKey(x => x.RefundPaymentId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Delivery>(delivery =>
        {
            delivery.ToTable("deliveries");
            delivery.HasKey(x => x.Id);
            delivery.Property(x => x.Id).ValueGeneratedNever();
            delivery.Property(x => x.ReceiverName).HasMaxLength(256).IsRequired();
            delivery.Property(x => x.ReceiverPhone).HasMaxLength(64).IsRequired();
            delivery.Property(x => x.Notes).HasMaxLength(2000);
            delivery.HasIndex(x => new { x.OrderId, x.DeliveredAt });
            delivery.HasOne<Order>()
                .WithMany(x => x.Deliveries)
                .HasForeignKey(x => x.OrderId)
                .OnDelete(DeleteBehavior.Cascade);
            delivery.HasOne<StoredFile>()
                .WithMany()
                .HasForeignKey(x => x.PhotoId)
                .OnDelete(DeleteBehavior.Restrict);
            delivery.HasMany(x => x.Lines)
                .WithOne()
                .HasForeignKey(x => x.DeliveryId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<DeliveryLine>(line =>
        {
            line.ToTable("delivery_lines");
            line.HasKey(x => x.Id);
            line.Property(x => x.Id).ValueGeneratedNever();
            line.Property(x => x.Quantity).HasPrecision(14, 3);
            line.HasIndex(x => new { x.DeliveryId, x.OrderLineId });
            line.HasOne<OrderLine>()
                .WithMany()
                .HasForeignKey(x => x.OrderLineId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<AuditLog>(audit =>
        {
            audit.ToTable("audit_logs");
            audit.HasKey(x => x.Id);
            audit.Property(x => x.Id).ValueGeneratedNever();
            audit.Property(x => x.EntityName).HasMaxLength(128).IsRequired();
            audit.Property(x => x.EntityId).HasMaxLength(128).IsRequired();
            audit.Property(x => x.Action).HasMaxLength(32).IsRequired();
            audit.Property(x => x.OldValuesJson).HasColumnType("jsonb");
            audit.Property(x => x.NewValuesJson).HasColumnType("jsonb");
            audit.HasIndex(x => new { x.EntityName, x.EntityId });
            audit.HasIndex(x => new { x.UserId, x.At });
            audit.HasIndex(x => x.At).IsDescending();
        });

        builder.Entity<OrderLink>(link =>
        {
            link.ToTable("order_links");
            link.HasKey(x => x.Id);
            link.Property(x => x.Id).ValueGeneratedNever();
            link.HasIndex(x => new { x.OrderId, x.LinkedOrderId }).IsUnique();
            link.HasOne<Order>()
                .WithMany()
                .HasForeignKey(x => x.OrderId)
                .OnDelete(DeleteBehavior.Cascade);
            link.HasOne<Order>()
                .WithMany()
                .HasForeignKey(x => x.LinkedOrderId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }

    private static bool SpecificationsEquals(OrderSpecifications? a, OrderSpecifications? b)
    {
        if (ReferenceEquals(a, b))
        {
            return true;
        }

        if (a is null || b is null || !string.Equals(a.Description, b.Description, StringComparison.Ordinal))
        {
            return false;
        }

        if (ReferenceEquals(a.AttachmentIds, b.AttachmentIds))
        {
            return true;
        }

        if (a.AttachmentIds is null || b.AttachmentIds is null)
        {
            return false;
        }

        return a.AttachmentIds.SequenceEqual(b.AttachmentIds);
    }

    private static int SpecificationsHash(OrderSpecifications? value)
    {
        if (value is null)
        {
            return 0;
        }

        var hash = new HashCode();
        hash.Add(value.Description, StringComparer.Ordinal);
        if (value.AttachmentIds is not null)
        {
            foreach (var id in value.AttachmentIds)
            {
                hash.Add(id);
            }
        }

        return hash.ToHashCode();
    }

    private static bool GuidListEquals(List<Guid>? a, List<Guid>? b)
    {
        if (ReferenceEquals(a, b))
        {
            return true;
        }

        if (a is null || b is null)
        {
            return false;
        }

        return a.SequenceEqual(b);
    }

    private static int GuidListHash(List<Guid>? value)
    {
        if (value is null)
        {
            return 0;
        }

        var hash = new HashCode();
        foreach (var id in value)
        {
            hash.Add(id);
        }

        return hash.ToHashCode();
    }

    private static bool SizeBreakdownEquals(
        IReadOnlyDictionary<string, decimal>? a,
        IReadOnlyDictionary<string, decimal>? b)
    {
        if (ReferenceEquals(a, b))
        {
            return true;
        }

        if (a is null || b is null || a.Count != b.Count)
        {
            return false;
        }

        foreach (var (key, value) in a)
        {
            if (!b.TryGetValue(key, out var otherValue) || value != otherValue)
            {
                return false;
            }
        }

        return true;
    }

    private static int SizeBreakdownHash(IReadOnlyDictionary<string, decimal>? value)
    {
        if (value is null)
        {
            return 0;
        }

        var hash = new HashCode();
        foreach (var (key, qty) in value.OrderBy(kv => kv.Key, StringComparer.Ordinal))
        {
            hash.Add(key, StringComparer.Ordinal);
            hash.Add(qty);
        }

        return hash.ToHashCode();
    }
}
