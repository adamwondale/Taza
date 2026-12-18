using Microsoft.EntityFrameworkCore;
using Taza.Application.Features.Orders;
using Taza.Domain.Clients;
using Taza.Domain.Common;
using Taza.Domain.Inventory;
using Taza.Domain.Orders;

namespace Taza.Infrastructure.Persistence;

public sealed class MasterDataSeedService(
    TazaDbContext db,
    TimeProvider timeProvider,
    IOrderNumberGenerator orderNumbers)
{
    public async Task EnsureStoresAsync(CancellationToken cancellationToken = default)
    {
        var existingCodes = await db.Locations
            .Select(x => x.Code)
            .ToListAsync(cancellationToken);

        var added = false;
        if (!existingCodes.Contains(Location.Store2F, StringComparer.OrdinalIgnoreCase))
        {
            db.Locations.Add(Location.Create(Location.Store2F, "2nd Floor Store", "የ2ኛ ፎቅ መጋዘን", 2));
            added = true;
        }

        if (!existingCodes.Contains(Location.Store6F, StringComparer.OrdinalIgnoreCase))
        {
            db.Locations.Add(Location.Create(Location.Store6F, "6th Floor Store", "የ6ኛ ፎቅ መጋዘን", 6));
            added = true;
        }

        if (added)
        {
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task<object?> SeedScenarioAsync(string scenario, CancellationToken cancellationToken = default)
    {
        await EnsureStoresAsync(cancellationToken);

        return scenario switch
        {
            "client-basic" => await SeedClientBasicAsync(cancellationToken),
            "items-basic" => await SeedItemsBasicAsync(cancellationToken),
            "order-pending-printing" => await SeedOrderPendingPrintingAsync(cancellationToken),
            _ => null,
        };
    }

    private async Task<Client> EnsureClientBasicAsync(CancellationToken cancellationToken)
    {
        var existing = await db.Clients
            .FirstOrDefaultAsync(x => x.Name == "Abebe Printing Buyer", cancellationToken);

        if (existing is not null)
        {
            return existing;
        }

        var client = Client.Create(
            name: "Abebe Printing Buyer",
            type: ClientType.Company,
            phones: ["0911000001"],
            createdAt: timeProvider.GetUtcNow()).Value;

        db.Clients.Add(client);
        await db.SaveChangesAsync(cancellationToken);
        return client;
    }

    private async Task<object> SeedClientBasicAsync(CancellationToken cancellationToken)
    {
        var client = await EnsureClientBasicAsync(cancellationToken);
        return new { clientId = client.Id };
    }

    private async Task<object> SeedOrderPendingPrintingAsync(CancellationToken cancellationToken)
    {
        var client = await EnsureClientBasicAsync(cancellationToken);
        var existing = await db.Orders
            .FirstOrDefaultAsync(x => x.ClientId == client.Id && x.Title == "A4 Flyers", cancellationToken);

        if (existing is not null)
        {
            return new { clientId = client.Id, orderId = existing.Id, orderNo = existing.OrderNo };
        }

        var actorId = await db.Users
            .AsNoTracking()
            .Where(x => x.UserName == "fm")
            .Select(x => x.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (actorId == Guid.Empty)
        {
            actorId = Guid.CreateVersion7();
        }

        var orderNo = await orderNumbers.NextAsync(cancellationToken);
        var deadline = timeProvider.GetAddisAbabaToday().AddDays(7);
        var created = Order.Create(
            orderNo: orderNo,
            clientId: client.Id,
            title: "A4 Flyers",
            specifications: new OrderSpecifications("Full color A4 flyers"),
            deadline: deadline,
            paymentTerms: PaymentTerms.OnDelivery,
            lines: [new OrderLineInput(OrderLineKind.Print, "A4 flyer", 1000m, "sheet", 12.50m)],
            actorId: actorId,
            createdAt: timeProvider.GetUtcNow());

        if (!created.IsSuccess)
        {
            throw new InvalidOperationException($"Failed to seed order-pending-printing: {created.Error?.Code}");
        }

        db.Orders.Add(created.Value);
        await db.SaveChangesAsync(cancellationToken);

        return new
        {
            clientId = client.Id,
            orderId = created.Value.Id,
            orderNo = created.Value.OrderNo,
        };
    }

    private async Task<object> SeedItemsBasicAsync(CancellationToken cancellationToken)
    {
        var locations = await db.Locations.ToDictionaryAsync(x => x.Code, StringComparer.OrdinalIgnoreCase, cancellationToken);
        var store2F = locations[Location.Store2F];
        var store6F = locations[Location.Store6F];

        var paper = await EnsureItemAsync(
            "PAPER-A4-80",
            "A4 Paper 80gsm",
            "ወረቀት A4 80ግራም",
            "Paper",
            "sheet",
            12.50m,
            store2F.Id,
            200m,
            cancellationToken);

        var fabric = await EnsureItemAsync(
            "FABRIC-COTTON",
            "Cotton Fabric",
            "የጥጥ ጨርቅ",
            "Fabric",
            "metre",
            350m,
            store6F.Id,
            50m,
            cancellationToken);

        await db.SaveChangesAsync(cancellationToken);
        return new
        {
            paperId = paper.Id,
            fabricId = fabric.Id,
            items = new[] { paper.Id, fabric.Id },
        };
    }

    private async Task<Item> EnsureItemAsync(
        string code,
        string nameEn,
        string nameAm,
        string category,
        string unit,
        decimal standardCost,
        Guid locationId,
        decimal reorderLevel,
        CancellationToken cancellationToken)
    {
        var existing = await db.Items
            .Include(x => x.Locations)
            .FirstOrDefaultAsync(x => x.Code == code, cancellationToken);

        if (existing is not null)
        {
            return existing;
        }

        var item = Item.Create(code, nameEn, nameAm, category, unit, standardCost, active: true).Value;
        item.SetReorderLevel(locationId, reorderLevel);
        db.Items.Add(item);
        return item;
    }
}
