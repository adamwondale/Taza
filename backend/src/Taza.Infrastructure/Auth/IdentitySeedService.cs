using Microsoft.EntityFrameworkCore;
using Taza.Application.Common.Auth;
using Taza.Domain.Users;
using Taza.Infrastructure.Persistence;

namespace Taza.Infrastructure.Auth;

public sealed class IdentitySeedService(
    TazaDbContext db,
    IUserRepository users,
    AuthSnapshotCache snapshots,
    MasterDataSeedService masterData)
{
    private static readonly (string UserName, Role Role, string DisplayName)[] TestUsers =
    [
        ("fm", Role.FirstManager, "First Manager"),
        ("sm", Role.SecondManager, "Second Manager"),
        ("designer1", Role.Designer, "Designer One"),
        ("accountant", Role.Accountant, "Accountant"),
        ("printlead", Role.PrintLead, "Print Lead"),
        ("printop", Role.PrintOperator, "Print Operator"),
        ("garmentlead", Role.GarmentLead, "Garment Lead"),
        ("garmentop", Role.GarmentOperator, "Garment Operator"),
        ("admin", Role.SystemAdmin, "System Admin"),
    ];

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        foreach (var (userName, role, displayName) in TestUsers)
        {
            if (await users.FindByUserNameAsync(userName, cancellationToken) is not null)
            {
                continue;
            }

            var result = await users.CreateAsync(new UserRecord
            {
                UserName = userName,
                Name = displayName,
                Role = role,
                Floor = FloorRules.DefaultFloorFor(role),
            }, "Test@12345", cancellationToken);

            if (!result.IsSuccess && result.Error?.Code != "USER_DUPLICATE_USERNAME")
            {
                throw new InvalidOperationException("Could not seed a test user.");
            }
        }
    }

    public async Task ResetAsync(CancellationToken cancellationToken = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.Database.ExecuteSqlRawAsync("""
            TRUNCATE TABLE notification_outbox, telegram_link_tokens, notifications, client_material_receipts, material_requirements,
                stock_count_lines, stock_counts, stock_transfers, damage_requests, stock_movements,
                approval_logs, proofs, stored_files, production_outputs, production_tickets, order_status_histories, order_lines,
                refund_decisions, credit_authorizations, cheque_events, payments, invoices, delivery_lines, deliveries, audit_logs, order_links, orders,
                clients, item_locations, items, locations, suppliers,
                refresh_tokens, asp_net_users, asp_net_roles, asp_net_user_claims,
                asp_net_user_logins, asp_net_user_tokens, asp_net_user_roles, asp_net_role_claims
                RESTART IDENTITY;
            DO $$
            DECLARE seq RECORD;
            BEGIN
                FOR seq IN
                    SELECT sequence_name
                    FROM information_schema.sequences
                    WHERE sequence_schema = 'public' AND sequence_name LIKE 'order_no_seq_%'
                LOOP
                    EXECUTE format('DROP SEQUENCE IF EXISTS public.%I CASCADE', seq.sequence_name);
                END LOOP;
            END $$;
            """, cancellationToken);

        db.ChangeTracker.Clear();
        await SeedAsync(cancellationToken);
        await masterData.EnsureStoresAsync(cancellationToken);
        await transaction.CommitAsync(CancellationToken.None);
        await snapshots.ClearAsync();
    }
}
