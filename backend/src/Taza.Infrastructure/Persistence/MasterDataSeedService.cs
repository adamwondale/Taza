using Microsoft.EntityFrameworkCore;
using SkiaSharp;
using Taza.Application.Features.Orders;
using Taza.Application.Files;
using Taza.Domain.Billing;
using Taza.Domain.Clients;
using Taza.Domain.Common;
using Taza.Domain.Files;
using Taza.Domain.Inventory;
using Taza.Domain.Orders;
using Taza.Domain.Users;

namespace Taza.Infrastructure.Persistence;

public sealed class MasterDataSeedService(
    TazaDbContext db,
    TimeProvider timeProvider,
    IOrderNumberGenerator orderNumbers,
    IFileStore fileStore,
    IThumbnailGenerator thumbnailGenerator)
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
            "stock-paper-1200" => await SeedStockPaper1200Async(cancellationToken),
            "order-pending-printing" => await SeedOrderPendingPrintingAsync(cancellationToken),
            "order-pending-garment" => await SeedOrderPendingGarmentAsync(cancellationToken),
            "order-awaiting-design-approval" => await SeedOrderAwaitingDesignApprovalAsync(cancellationToken),
            "order-design-approved-printing" => await SeedOrderDesignApprovedPrintingAsync(cancellationToken),
            "order-design-approved-garment" => await SeedOrderDesignApprovedGarmentAsync(cancellationToken),
            "order-design-approved-mixed" => await SeedOrderDesignApprovedMixedAsync(cancellationToken),
            "order-sample-approved-ready" => await SeedOrderSampleApprovedReadyAsync(cancellationToken),
            "order-sample-approved-mixed" => await SeedOrderSampleApprovedMixedAsync(cancellationToken),
            "order-production-completed-unpaid" => await SeedOrderProductionCompletedUnpaidAsync(cancellationToken),
            "order-ready-for-delivery" => await SeedOrderReadyForDeliveryAsync(cancellationToken),
            "order-quotation-pdf" => await SeedOrderQuotationPdfAsync(cancellationToken),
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

        var actorId = await ResolveUserIdAsync("fm", cancellationToken);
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

    private async Task<object> SeedOrderPendingGarmentAsync(CancellationToken cancellationToken)
    {
        var client = await EnsureClientBasicAsync(cancellationToken);
        var existing = await db.Orders
            .FirstOrDefaultAsync(x => x.ClientId == client.Id && x.Title == "Polo Shirts", cancellationToken);

        if (existing is not null)
        {
            return new { clientId = client.Id, orderId = existing.Id, orderNo = existing.OrderNo };
        }

        var actorId = await ResolveUserIdAsync("fm", cancellationToken);
        var orderNo = await orderNumbers.NextAsync(cancellationToken);
        var deadline = timeProvider.GetAddisAbabaToday().AddDays(7);
        var created = Order.Create(
            orderNo: orderNo,
            clientId: client.Id,
            title: "Polo Shirts",
            specifications: new OrderSpecifications("Embroidered cotton polo shirts"),
            deadline: deadline,
            paymentTerms: PaymentTerms.OnDelivery,
            lines: [new OrderLineInput(OrderLineKind.Garment, "Polo Shirts", 50m, "pcs", 250m, new Dictionary<string, decimal> { ["M"] = 50m })],
            actorId: actorId,
            createdAt: timeProvider.GetUtcNow());

        if (!created.IsSuccess)
        {
            throw new InvalidOperationException($"Failed to seed order-pending-garment: {created.Error?.Code}");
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

    private async Task<object> SeedOrderAwaitingDesignApprovalAsync(CancellationToken cancellationToken)
    {
        var client = await EnsureClientBasicAsync(cancellationToken);
        var existing = await db.Orders
            .Include(x => x.Proofs)
            .FirstOrDefaultAsync(x => x.ClientId == client.Id && x.Title == "Brochure Design Proof", cancellationToken);

        if (existing is not null)
        {
            var existingProof = existing.Proofs.OrderByDescending(p => p.Version).FirstOrDefault();
            return new
            {
                clientId = client.Id,
                orderId = existing.Id,
                orderNo = existing.OrderNo,
                proofId = existingProof?.Id,
                fileId = existingProof?.FileIds.FirstOrDefault(),
            };
        }

        var fmId = await ResolveUserIdAsync("fm", cancellationToken);
        var smId = await ResolveUserIdAsync("sm", cancellationToken);
        var designerId = await ResolveUserIdAsync("designer1", cancellationToken);
        var now = timeProvider.GetUtcNow();

        var orderNo = await orderNumbers.NextAsync(cancellationToken);
        var deadline = timeProvider.GetAddisAbabaToday().AddDays(7);
        var created = Order.Create(
            orderNo: orderNo,
            clientId: client.Id,
            title: "Brochure Design Proof",
            specifications: new OrderSpecifications("Tri-fold glossy brochure"),
            deadline: deadline,
            paymentTerms: PaymentTerms.OnDelivery,
            lines: [new OrderLineInput(OrderLineKind.Print, "Tri-fold brochure", 500m, "sheet", 18.00m)],
            actorId: fmId,
            createdAt: now);

        if (!created.IsSuccess)
        {
            throw new InvalidOperationException($"Failed to seed order-awaiting-design-approval: {created.Error?.Code}");
        }

        var order = created.Value;
        var jpegBytes = CreateSampleProofJpeg();
        var fileId = Guid.CreateVersion7();
        var objectKey = $"files/{now:yyyy/MM}/{fileId:N}.jpg";
        var thumbnailKey = $"thumbnails/{now:yyyy/MM}/{fileId:N}.png";

        await fileStore.EnsureBucketAsync(cancellationToken);
        using (var jpegStream = new MemoryStream(jpegBytes, writable: false))
        {
            var thumb = await thumbnailGenerator.GenerateThumbnailAsync(
                jpegStream,
                ".jpg",
                "image/jpeg",
                maxDimensionPx: 400,
                cancellationToken);
            jpegStream.Position = 0;

            await fileStore.PutAsync(objectKey, jpegStream, "image/jpeg", cancellationToken);

            if (thumb is not null)
            {
                using var thumbStream = new MemoryStream(thumb.Bytes, writable: false);
                await fileStore.PutAsync(thumbnailKey, thumbStream, thumb.ContentType, cancellationToken);
            }
            else
            {
                thumbnailKey = null!;
            }
        }

        var storedFileResult = StoredFile.Create(
            "proof-v1.jpg",
            "image/jpeg",
            jpegBytes.Length,
            objectKey,
            thumbnailKey,
            designerId,
            now,
            order.Id,
            fileId);

        if (!storedFileResult.IsSuccess)
        {
            throw new InvalidOperationException($"Failed to create seed proof file: {storedFileResult.Error?.Code}");
        }

        var startResult = order.Apply(
            "start-design",
            new OrderActionContext(Role.SecondManager, smId, now.AddMinutes(1), DesignerId: designerId));
        var uploadResult = order.Apply(
            "upload-proof",
            new OrderActionContext(Role.Designer, designerId, now.AddMinutes(2), FileIds: [storedFileResult.Value.Id]));
        var shareResult = order.Apply(
            "mark-proof-shared",
            new OrderActionContext(Role.FirstManager, fmId, now.AddMinutes(3), ShareChannel: ShareChannel.Telegram));

        if (!startResult.IsSuccess || !uploadResult.IsSuccess || !shareResult.IsSuccess)
        {
            throw new InvalidOperationException("Failed to transition seeded order to AwaitingDesignApproval.");
        }

        db.Orders.Add(order);
        db.StoredFiles.Add(storedFileResult.Value);
        await db.SaveChangesAsync(cancellationToken);

        var proofId = order.Proofs.OrderByDescending(p => p.Version).First().Id;
        return new
        {
            clientId = client.Id,
            orderId = order.Id,
            orderNo = order.OrderNo,
            proofId,
            fileId = storedFileResult.Value.Id,
        };
    }

    private async Task<object> SeedOrderDesignApprovedPrintingAsync(CancellationToken cancellationToken)
    {
        var (client, order, tickets) = await EnsureDesignApprovedOrderAsync(
            title: "Banner Sample Printing",
            specifications: "Large outdoor vinyl banner",
            lines: [new OrderLineInput(OrderLineKind.Print, "Banner", 2m, "pcs", 850.00m)],
            cancellationToken);

        return new
        {
            clientId = client.Id,
            orderId = order.Id,
            orderNo = order.OrderNo,
            ticketId = tickets.FirstOrDefault()?.Id,
        };
    }

    private async Task<object> SeedOrderDesignApprovedGarmentAsync(CancellationToken cancellationToken)
    {
        var (client, order, tickets) = await EnsureDesignApprovedOrderAsync(
            title: "Polo Shirts Sample",
            specifications: "Embroidered chest logo",
            lines:
            [
                new OrderLineInput(
                    OrderLineKind.Garment,
                    "Polo Shirts",
                    50m,
                    "pcs",
                    450.00m,
                    new Dictionary<string, decimal> { ["M"] = 25m, ["L"] = 25m }),
            ],
            cancellationToken);

        return new
        {
            clientId = client.Id,
            orderId = order.Id,
            orderNo = order.OrderNo,
            ticketId = tickets.FirstOrDefault()?.Id,
        };
    }

    private async Task<object> SeedOrderDesignApprovedMixedAsync(CancellationToken cancellationToken)
    {
        var (client, order, tickets) = await EnsureDesignApprovedOrderAsync(
            title: "Mixed Campaign Sample",
            specifications: "Print banner and garment t-shirt",
            lines:
            [
                new OrderLineInput(OrderLineKind.Print, "Banner", 2m, "pcs", 850.00m),
                new OrderLineInput(
                    OrderLineKind.Garment,
                    "T-shirt",
                    100m,
                    "pcs",
                    250.00m,
                    new Dictionary<string, decimal> { ["M"] = 50m, ["L"] = 50m }),
            ],
            cancellationToken);

        return new
        {
            clientId = client.Id,
            orderId = order.Id,
            orderNo = order.OrderNo,
            printTicketId = tickets.FirstOrDefault(t => t.Floor == 2)?.Id,
            garmentTicketId = tickets.FirstOrDefault(t => t.Floor == 6)?.Id,
            tickets = tickets.Select(t => new { id = t.Id, floor = t.Floor, orderLineId = t.OrderLineId }).ToList(),
        };
    }

    private async Task<object> SeedOrderSampleApprovedReadyAsync(CancellationToken cancellationToken)
    {
        var client = await EnsureClientBasicAsync(cancellationToken);
        await SeedStockPaper1200Async(cancellationToken);

        var paper = await db.Items
            .SingleAsync(x => x.Code == "PAPER-A4-80", cancellationToken);
        var store2F = await db.Locations
            .SingleAsync(x => x.Code == Location.Store2F, cancellationToken);

        const string title = "Sample Approved Flyer Batch";
        var existing = await db.Orders
            .Include(x => x.Lines)
            .FirstOrDefaultAsync(x => x.ClientId == client.Id && x.Title == title, cancellationToken);

        if (existing is not null)
        {
            return new
            {
                clientId = client.Id,
                orderId = existing.Id,
                orderNo = existing.OrderNo,
                itemId = paper.Id,
                itemCode = paper.Code,
            };
        }

        var (_, order, sampleTickets) = await EnsureDesignApprovedOrderAsync(
            title: title,
            specifications: "A4 full-color flyers ready for mass production",
            lines: [new OrderLineInput(OrderLineKind.Print, "Flyer A4", 1000m, "pcs", 5.00m)],
            cancellationToken);

        var smId = await ResolveUserIdAsync("sm", cancellationToken);
        var now = timeProvider.GetUtcNow();

        foreach (var ticket in sampleTickets)
        {
            ticket.MarkReady(now);
        }

        order.Apply(
            "mark-sample-ready",
            new OrderActionContext(
                Role.SecondManager,
                smId,
                now.AddMinutes(1),
                TicketFloor: 2,
                TicketHasPhoto: true,
                IsTicketAssignedToActor: true,
                AllSampleTicketsReady: true));
        order.Apply("mark-sample-presented", new OrderActionContext(Role.SecondManager, smId, now.AddMinutes(2)));
        order.Apply("log-sample-decision", new OrderActionContext(Role.SecondManager, smId, now.AddMinutes(3), Decision: ClientDecision.Approved));

        var itemLocation = await db.ItemLocations
            .SingleAsync(x => x.ItemId == paper.Id && x.LocationId == store2F.Id, cancellationToken);
        var reserved = StockLedger.Post(
            itemLocation,
            new StockPostRequest(
                ItemCode: paper.Code,
                LocationCode: store2F.Code,
                Type: StockMovementType.Reserve,
                Quantity: 1000m,
                At: now.AddMinutes(4),
                OrderId: order.Id,
                Reference: order.OrderNo,
                Reason: "Seed mass production reservation",
                ApprovedBy: smId));
        if (!reserved.IsSuccess)
        {
            throw new InvalidOperationException($"Failed to reserve stock for seed order: {reserved.Error?.Code}");
        }

        db.StockMovements.Add(reserved.Value.Movement);

        var requirement = MaterialRequirement.Create(
            order.Id,
            order.Lines[0].Id,
            paper.Id,
            store2F.Id,
            paper.NameEn,
            1000m,
            paper.Unit,
            MaterialSource.Taza,
            MaterialStage.Production).Value;
        requirement.ApplyReservedQty(1000m);
        db.MaterialRequirements.Add(requirement);
        order.SetMaterialStatus(MaterialStatus.Ready);

        await db.SaveChangesAsync(cancellationToken);

        return new
        {
            clientId = client.Id,
            orderId = order.Id,
            orderNo = order.OrderNo,
            itemId = paper.Id,
            itemCode = paper.Code,
        };
    }

    private async Task<object> SeedOrderSampleApprovedMixedAsync(CancellationToken cancellationToken)
    {
        var client = await EnsureClientBasicAsync(cancellationToken);
        const string title = "Sample Approved Mixed Campaign";
        var existing = await db.Orders
            .Include(x => x.Lines)
            .FirstOrDefaultAsync(x => x.ClientId == client.Id && x.Title == title, cancellationToken);

        if (existing is not null)
        {
            return new
            {
                clientId = client.Id,
                orderId = existing.Id,
                orderNo = existing.OrderNo,
            };
        }

        var (_, order, sampleTickets) = await EnsureDesignApprovedOrderAsync(
            title: title,
            specifications: "Print banner and garment t-shirt ready for mass production",
            lines:
            [
                new OrderLineInput(OrderLineKind.Print, "Banner", 2m, "pcs", 850.00m),
                new OrderLineInput(
                    OrderLineKind.Garment,
                    "T-shirt",
                    100m,
                    "pcs",
                    250.00m,
                    new Dictionary<string, decimal> { ["S"] = 40m, ["M"] = 60m }),
            ],
            cancellationToken);

        var smId = await ResolveUserIdAsync("sm", cancellationToken);
        var now = timeProvider.GetUtcNow();

        foreach (var ticket in sampleTickets)
        {
            ticket.MarkReady(now);
        }

        order.Apply(
            "mark-sample-ready",
            new OrderActionContext(
                Role.SecondManager,
                smId,
                now.AddMinutes(1),
                TicketFloor: 2,
                TicketHasPhoto: true,
                IsTicketAssignedToActor: true,
                AllSampleTicketsReady: true));
        order.Apply("mark-sample-presented", new OrderActionContext(Role.SecondManager, smId, now.AddMinutes(2)));
        order.Apply("log-sample-decision", new OrderActionContext(Role.SecondManager, smId, now.AddMinutes(3), Decision: ClientDecision.Approved));
        order.SetMaterialStatus(MaterialStatus.External);

        await db.SaveChangesAsync(cancellationToken);

        return new
        {
            clientId = client.Id,
            orderId = order.Id,
            orderNo = order.OrderNo,
        };
    }

    private async Task<(Client Client, Order Order, List<ProductionTicket> Tickets)> EnsureDesignApprovedOrderAsync(
        string title,
        string specifications,
        IReadOnlyList<OrderLineInput> lines,
        CancellationToken cancellationToken)
    {
        var client = await EnsureClientBasicAsync(cancellationToken);
        var existing = await db.Orders
            .Include(x => x.Proofs)
            .Include(x => x.Lines)
            .FirstOrDefaultAsync(x => x.ClientId == client.Id && x.Title == title, cancellationToken);

        if (existing is not null)
        {
            var existingTickets = await db.ProductionTickets
                .Where(t => t.OrderId == existing.Id)
                .OrderBy(t => t.Floor)
                .ToListAsync(cancellationToken);
            return (client, existing, existingTickets);
        }

        var fmId = await ResolveUserIdAsync("fm", cancellationToken);
        var smId = await ResolveUserIdAsync("sm", cancellationToken);
        var designerId = await ResolveUserIdAsync("designer1", cancellationToken);
        var now = timeProvider.GetUtcNow();

        var orderNo = await orderNumbers.NextAsync(cancellationToken);
        var deadline = timeProvider.GetAddisAbabaToday().AddDays(7);
        var created = Order.Create(
            orderNo: orderNo,
            clientId: client.Id,
            title: title,
            specifications: new OrderSpecifications(specifications),
            deadline: deadline,
            paymentTerms: PaymentTerms.OnDelivery,
            lines: lines,
            actorId: fmId,
            createdAt: now);

        if (!created.IsSuccess)
        {
            throw new InvalidOperationException($"Failed to seed '{title}': {created.Error?.Code}");
        }

        var order = created.Value;
        var jpegBytes = CreateSampleProofJpeg();
        var fileId = Guid.CreateVersion7();
        var objectKey = $"files/{now:yyyy/MM}/{fileId:N}.jpg";
        var thumbnailKey = $"thumbnails/{now:yyyy/MM}/{fileId:N}.png";

        await fileStore.EnsureBucketAsync(cancellationToken);
        using (var jpegStream = new MemoryStream(jpegBytes, writable: false))
        {
            var thumb = await thumbnailGenerator.GenerateThumbnailAsync(
                jpegStream,
                ".jpg",
                "image/jpeg",
                maxDimensionPx: 400,
                cancellationToken);
            jpegStream.Position = 0;

            await fileStore.PutAsync(objectKey, jpegStream, "image/jpeg", cancellationToken);

            if (thumb is not null)
            {
                using var thumbStream = new MemoryStream(thumb.Bytes, writable: false);
                await fileStore.PutAsync(thumbnailKey, thumbStream, thumb.ContentType, cancellationToken);
            }
            else
            {
                thumbnailKey = null!;
            }
        }

        var storedFileResult = StoredFile.Create(
            "proof-v1.jpg",
            "image/jpeg",
            jpegBytes.Length,
            objectKey,
            thumbnailKey,
            designerId,
            now,
            order.Id,
            fileId);

        if (!storedFileResult.IsSuccess)
        {
            throw new InvalidOperationException($"Failed to create seed proof file for '{title}': {storedFileResult.Error?.Code}");
        }

        var startResult = order.Apply(
            "start-design",
            new OrderActionContext(Role.SecondManager, smId, now.AddMinutes(1), DesignerId: designerId));
        var uploadResult = order.Apply(
            "upload-proof",
            new OrderActionContext(Role.Designer, designerId, now.AddMinutes(2), FileIds: [storedFileResult.Value.Id]));
        var shareResult = order.Apply(
            "mark-proof-shared",
            new OrderActionContext(Role.FirstManager, fmId, now.AddMinutes(3), ShareChannel: ShareChannel.Telegram));
        var approveResult = order.Apply(
            "log-design-decision",
            new OrderActionContext(
                Role.FirstManager,
                fmId,
                now.AddMinutes(4),
                Decision: ClientDecision.Approved,
                ClientContact: "Client Phone"));
        var autoStartResult = order.Apply(
            "auto-start-sample",
            new OrderActionContext(Role.FirstManager, fmId, now.AddMinutes(4)));

        if (!startResult.IsSuccess
            || !uploadResult.IsSuccess
            || !shareResult.IsSuccess
            || !approveResult.IsSuccess
            || !autoStartResult.IsSuccess)
        {
            throw new InvalidOperationException($"Failed to transition seeded order '{title}' to SampleInProduction.");
        }

        var createdTickets = new List<ProductionTicket>();
        foreach (var evt in autoStartResult.Value.OfType<SampleTicketCreatedEvent>())
        {
            var ticketResult = ProductionTicket.CreateSample(
                evt.OrderId,
                evt.OrderLineId,
                evt.Floor,
                now.AddMinutes(4),
                evt.Notes,
                order.SampleRevisions);
            if (!ticketResult.IsSuccess)
            {
                throw new InvalidOperationException($"Failed to create sample ticket for '{title}': {ticketResult.Error?.Code}");
            }

            createdTickets.Add(ticketResult.Value);
        }

        db.Orders.Add(order);
        db.StoredFiles.Add(storedFileResult.Value);
        db.ProductionTickets.AddRange(createdTickets);
        await db.SaveChangesAsync(cancellationToken);

        return (client, order, createdTickets.OrderBy(t => t.Floor).ToList());
    }

    private async Task<Guid> ResolveUserIdAsync(string userName, CancellationToken cancellationToken)
    {
        var userId = await db.Users
            .AsNoTracking()
            .Where(x => x.UserName == userName)
            .Select(x => x.Id)
            .FirstOrDefaultAsync(cancellationToken);

        return userId == Guid.Empty ? Guid.CreateVersion7() : userId;
    }

    private static byte[] CreateSampleProofJpeg()
    {
        using var surface = SKSurface.Create(new SKImageInfo(480, 320));
        var canvas = surface.Canvas;
        canvas.Clear(new SKColor(245, 247, 250));

        using var bannerPaint = new SKPaint
        {
            Color = new SKColor(27, 77, 137),
            IsAntialias = true,
        };
        canvas.DrawRect(new SKRect(0, 0, 480, 88), bannerPaint);

        using var accentPaint = new SKPaint
        {
            Color = new SKColor(230, 126, 34),
            IsAntialias = true,
        };
        canvas.DrawRect(new SKRect(24, 120, 456, 288), accentPaint);

        canvas.Flush();
        using var snapshot = surface.Snapshot();
        using var encoded = snapshot.Encode(SKEncodedImageFormat.Jpeg, 85);
        return encoded.ToArray();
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

    private async Task<object> SeedStockPaper1200Async(CancellationToken cancellationToken)
    {
        await SeedItemsBasicAsync(cancellationToken);

        var paper = await db.Items
            .SingleAsync(x => x.Code == "PAPER-A4-80", cancellationToken);
        var store2F = await db.Locations
            .SingleAsync(x => x.Code == Location.Store2F, cancellationToken);

        var hasMovements = await db.StockMovements
            .AnyAsync(x => x.ItemId == paper.Id && x.LocationId == store2F.Id, cancellationToken);

        if (!hasMovements)
        {
            var itemLocation = await db.ItemLocations
                .SingleAsync(x => x.ItemId == paper.Id && x.LocationId == store2F.Id, cancellationToken);
            var now = timeProvider.GetUtcNow();
            var smId = await ResolveUserIdAsync("sm", cancellationToken);
            var posted = StockLedger.Post(
                itemLocation,
                new StockPostRequest(
                    ItemCode: paper.Code,
                    LocationCode: store2F.Code,
                    Type: StockMovementType.StockIn,
                    Quantity: 1200m,
                    At: now,
                    UnitCost: 2.50m,
                    Reference: "SEED-001",
                    ApprovedBy: smId,
                    MovementDate: DateOnly.FromDateTime(now.UtcDateTime)));

            if (!posted.IsSuccess)
            {
                throw new InvalidOperationException($"Failed to seed stock-paper-1200: {posted.Error?.Code}");
            }

            db.StockMovements.Add(posted.Value.Movement);
            await db.SaveChangesAsync(cancellationToken);
        }

        return new
        {
            paperId = paper.Id,
            locationCode = store2F.Code,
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

    private async Task<object> SeedOrderProductionCompletedUnpaidAsync(CancellationToken cancellationToken)
    {
        const string title = "Production Completed Unpaid Seed";
        var client = await EnsureClientBasicAsync(cancellationToken);
        var existing = await db.Orders
            .FirstOrDefaultAsync(x => x.ClientId == client.Id && x.Title == title, cancellationToken);
        if (existing is not null)
        {
            return new
            {
                clientId = client.Id,
                orderId = existing.Id,
                orderNo = existing.OrderNo,
            };
        }

        var fmId = await ResolveUserIdAsync("fm", cancellationToken);
        var smId = await ResolveUserIdAsync("sm", cancellationToken);
        var designerId = await ResolveUserIdAsync("designer1", cancellationToken);
        var accountantId = await ResolveUserIdAsync("accountant", cancellationToken);
        var now = timeProvider.GetUtcNow();
        var today = timeProvider.GetAddisAbabaToday();

        var orderNo = await orderNumbers.NextAsync(cancellationToken);
        var order = Order.Create(
            orderNo,
            client.Id,
            title,
            new OrderSpecifications("1000 brochures A4 matte", null),
            today.AddDays(7),
            PaymentTerms.Deposit,
            [new OrderLineInput(OrderLineKind.Print, "A4 Brochure", 1000m, "piece", 50.00m)],
            smId,
            now,
            OrderPriority.Normal,
            sampleRequired: true,
            depositPercent: 50,
            depositGate: DepositGate.BeforeProduction,
            discount: 0m).Value;

        var fileId = Guid.CreateVersion7();
        var storedFile = StoredFile.Create(
            "proof-p09.png",
            "image/png",
            100,
            $"files/{now:yyyy/MM}/{fileId:N}.png",
            null,
            designerId,
            now,
            order.Id,
            fileId).Value;

        db.Orders.Add(order);
        db.StoredFiles.Add(storedFile);

        order.Apply("start-design", new OrderActionContext(Role.SecondManager, smId, now.AddMinutes(1), DesignerId: designerId, DepositSatisfied: true));
        order.Apply("upload-proof", new OrderActionContext(Role.Designer, designerId, now.AddMinutes(2), FileIds: [storedFile.Id]));
        order.Apply("mark-proof-shared", new OrderActionContext(Role.FirstManager, fmId, now.AddMinutes(3), ShareChannel: ShareChannel.Telegram));
        order.Apply("log-design-decision", new OrderActionContext(Role.FirstManager, fmId, now.AddMinutes(4), Decision: ClientDecision.Approved, ClientContact: "Abebe"));
        order.Apply("auto-start-sample", new OrderActionContext(Role.FirstManager, fmId, now.AddMinutes(4)));
        order.Apply("mark-sample-ready", new OrderActionContext(Role.SecondManager, smId, now.AddMinutes(5), TicketFloor: 2, TicketHasPhoto: true, IsTicketAssignedToActor: true, AllSampleTicketsReady: true));
        order.Apply("mark-sample-presented", new OrderActionContext(Role.SecondManager, smId, now.AddMinutes(6)));
        order.Apply("log-sample-decision", new OrderActionContext(Role.SecondManager, smId, now.AddMinutes(7), Decision: ClientDecision.Approved));
        order.SetMaterialStatus(MaterialStatus.External);
        var authMass = order.Apply("authorize-mass-production", new OrderActionContext(Role.SecondManager, smId, now.AddMinutes(8), DepositSatisfied: true));
        if (!authMass.IsSuccess)
        {
            throw new InvalidOperationException($"Failed to authorize mass production for seed order-production-completed-unpaid: {authMass.Error?.Code} (status={order.Status})");
        }
        var completed = order.Apply("report-production-complete", new OrderActionContext(Role.SecondManager, smId, now.AddMinutes(9), AllMassTicketsCompleted: true));
        if (!completed.IsSuccess)
        {
            throw new InvalidOperationException($"Failed to seed order-production-completed-unpaid: {completed.Error?.Code} (status={order.Status})");
        }

        var depositInvoice = Invoice.Create(
            order.Id,
            order.Status,
            order.TotalAmount,
            [],
            InvoiceType.Deposit,
            25_000.00m,
            0m,
            0m,
            "FS-DEP-001",
            accountantId,
            now.AddMinutes(10)).Value;

        var depositPayment = Payment.CreateReceipt(
            order.Id,
            25_000.00m,
            order.TotalAmount,
            PaymentMethod.Cash,
            "DEP-SEED-001",
            null,
            null,
            now.AddMinutes(10),
            null,
            accountantId,
            now.AddMinutes(10)).Value;

        order.SetPaymentStatus(PaymentStatus.Partial);

        db.Invoices.Add(depositInvoice);
        db.Payments.Add(depositPayment);
        await db.SaveChangesAsync(cancellationToken);

        return new
        {
            clientId = client.Id,
            orderId = order.Id,
            orderNo = order.OrderNo,
        };
    }

    private async Task<object> SeedOrderReadyForDeliveryAsync(CancellationToken cancellationToken)
    {
        var existing = await db.Orders
            .FirstOrDefaultAsync(x => x.Title == "Ready For Delivery Flyers (P10)", cancellationToken);
        if (existing is not null)
        {
            return new
            {
                clientId = existing.ClientId,
                orderId = existing.Id,
                orderNo = existing.OrderNo,
            };
        }

        var client = await EnsureClientBasicAsync(cancellationToken);
        var fmId = await db.Users.Where(x => x.UserName == "fm").Select(x => x.Id).SingleAsync(cancellationToken);
        var smId = await db.Users.Where(x => x.UserName == "sm").Select(x => x.Id).SingleAsync(cancellationToken);
        var designerId = await db.Users.Where(x => x.UserName == "designer1").Select(x => x.Id).SingleAsync(cancellationToken);
        var accountantId = await db.Users.Where(x => x.UserName == "accountant").Select(x => x.Id).SingleAsync(cancellationToken);

        var now = timeProvider.GetUtcNow();
        var today = timeProvider.GetAddisAbabaToday();
        var orderNo = await orderNumbers.NextAsync(cancellationToken);

        var order = Order.Create(
            orderNo,
            client.Id,
            "Ready For Delivery Flyers (P10)",
            new OrderSpecifications("1000 A4 flyers ready for delivery"),
            today.AddDays(5),
            PaymentTerms.OnDelivery,
            [new OrderLineInput(OrderLineKind.Print, "A4 flyers", 1000m, "sheet", 50m)],
            fmId,
            now,
            OrderPriority.Normal,
            sampleRequired: true,
            depositPercent: 50,
            depositGate: DepositGate.BeforeProduction,
            discount: 0m).Value;

        var fileId = Guid.CreateVersion7();
        var storedFile = StoredFile.Create(
            "proof-p10.png",
            "image/png",
            100,
            $"files/{now:yyyy/MM}/{fileId:N}.png",
            null,
            designerId,
            now,
            order.Id,
            fileId).Value;

        db.Orders.Add(order);
        db.StoredFiles.Add(storedFile);

        order.Apply("start-design", new OrderActionContext(Role.SecondManager, smId, now.AddMinutes(1), DesignerId: designerId, DepositSatisfied: true));
        order.Apply("upload-proof", new OrderActionContext(Role.Designer, designerId, now.AddMinutes(2), FileIds: [storedFile.Id]));
        order.Apply("mark-proof-shared", new OrderActionContext(Role.FirstManager, fmId, now.AddMinutes(3), ShareChannel: ShareChannel.Telegram));
        order.Apply("log-design-decision", new OrderActionContext(Role.FirstManager, fmId, now.AddMinutes(4), Decision: ClientDecision.Approved, ClientContact: "Abebe"));
        order.Apply("auto-start-sample", new OrderActionContext(Role.FirstManager, fmId, now.AddMinutes(4)));
        order.Apply("mark-sample-ready", new OrderActionContext(Role.SecondManager, smId, now.AddMinutes(5), TicketFloor: 2, TicketHasPhoto: true, IsTicketAssignedToActor: true, AllSampleTicketsReady: true));
        order.Apply("mark-sample-presented", new OrderActionContext(Role.SecondManager, smId, now.AddMinutes(6)));
        order.Apply("log-sample-decision", new OrderActionContext(Role.SecondManager, smId, now.AddMinutes(7), Decision: ClientDecision.Approved));
        order.SetMaterialStatus(MaterialStatus.External);
        var authMass = order.Apply("authorize-mass-production", new OrderActionContext(Role.SecondManager, smId, now.AddMinutes(8), DepositSatisfied: true));
        if (!authMass.IsSuccess)
        {
            throw new InvalidOperationException($"Failed to authorize mass production for seed order-ready-for-delivery: {authMass.Error?.Code} (status={order.Status})");
        }

        var completed = order.Apply("report-production-complete", new OrderActionContext(Role.SecondManager, smId, now.AddMinutes(9), AllMassTicketsCompleted: true));
        if (!completed.IsSuccess)
        {
            throw new InvalidOperationException($"Failed to complete production for seed order-ready-for-delivery: {completed.Error?.Code} (status={order.Status})");
        }

        var fullInvoice = Invoice.Create(
            order.Id,
            order.Status,
            order.TotalAmount,
            [],
            InvoiceType.Final,
            order.TotalAmount,
            0m,
            0m,
            "FS-P10-001",
            accountantId,
            now.AddMinutes(10)).Value;

        var fullPayment = Payment.CreateReceipt(
            order.Id,
            order.TotalAmount,
            order.TotalAmount,
            PaymentMethod.BankTransfer,
            "P10-SEED-001",
            "CBE",
            null,
            now.AddMinutes(10),
            null,
            accountantId,
            now.AddMinutes(10)).Value;

        order.SetPaymentStatus(PaymentStatus.Paid);
        var ready = order.Apply("auto-ready-for-delivery", new OrderActionContext(Role.Accountant, accountantId, now.AddMinutes(11)));
        if (!ready.IsSuccess)
        {
            throw new InvalidOperationException($"Failed to mark ready for delivery for seed order-ready-for-delivery: {ready.Error?.Code} (status={order.Status})");
        }

        db.Invoices.Add(fullInvoice);
        db.Payments.Add(fullPayment);
        await db.SaveChangesAsync(cancellationToken);

        return new
        {
            clientId = client.Id,
            orderId = order.Id,
            orderNo = order.OrderNo,
        };
    }

    private async Task<object> SeedOrderQuotationPdfAsync(CancellationToken cancellationToken)
    {
        var client = await EnsureClientBasicAsync(cancellationToken);
        var existing = await db.Orders
            .FirstOrDefaultAsync(x => x.ClientId == client.Id && x.Title == "Corporate Brochures (Quotation)", cancellationToken);

        if (existing is not null)
        {
            return new { clientId = client.Id, orderId = existing.Id, orderNo = existing.OrderNo };
        }

        var actorId = await ResolveUserIdAsync("fm", cancellationToken);
        var orderNo = await orderNumbers.NextAsync(cancellationToken);
        var deadline = timeProvider.GetAddisAbabaToday().AddDays(10);
        var created = Order.Create(
            orderNo: orderNo,
            clientId: client.Id,
            title: "Corporate Brochures (Quotation)",
            specifications: new OrderSpecifications("Tri-fold glossy A4 brochures"),
            deadline: deadline,
            paymentTerms: PaymentTerms.Deposit,
            lines:
            [
                new OrderLineInput(OrderLineKind.Print, "Tri-fold brochure 150gsm", 2000m, "piece", 18.50m),
                new OrderLineInput(OrderLineKind.Service, "Lamination & folding", 2000m, "piece", 2.00m),
            ],
            actorId: actorId,
            createdAt: timeProvider.GetUtcNow(),
            depositPercent: 50,
            discount: 1000m);

        if (!created.IsSuccess)
        {
            throw new InvalidOperationException($"Failed to seed order-quotation-pdf: {created.Error?.Code}");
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
}
