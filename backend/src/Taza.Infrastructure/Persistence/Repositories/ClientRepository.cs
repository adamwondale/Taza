using Microsoft.EntityFrameworkCore;
using Taza.Application.Features.Clients;
using Taza.Domain.Clients;

namespace Taza.Infrastructure.Persistence.Repositories;

internal sealed class ClientRepository(TazaDbContext db) : IClientRepository
{
    public async Task<Client?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        await db.Clients.SingleOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task<(IReadOnlyList<Client> Items, int Total)> ListAsync(
        string? query,
        ClientType? type,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var clients = db.Clients.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(query))
        {
            var trimmed = query.Trim();
            var escaped = trimmed
                .Replace("\\", "\\\\", StringComparison.Ordinal)
                .Replace("%", "\\%", StringComparison.Ordinal)
                .Replace("_", "\\_", StringComparison.Ordinal);
            var pattern = $"%{escaped}%";
            var normalizedPhone = PhoneNormalizer.Normalize(trimmed);

            clients = clients.Where(c =>
                EF.Functions.ILike(c.Name, pattern, "\\")
                || (c.Tin != null && EF.Functions.ILike(c.Tin, pattern, "\\"))
                || EF.Functions.ILike(c.PhonesSearch, pattern, "\\")
                || (normalizedPhone != null && c.NormalizedPhones.Contains(normalizedPhone)));
        }

        if (type is { } filterType)
        {
            clients = clients.Where(c => c.Type == filterType);
        }

        var total = await clients.CountAsync(cancellationToken);
        var items = await clients
            .OrderBy(c => c.Name)
            .ThenBy(c => c.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, total);
    }

    public async Task<IReadOnlyList<Client>> FindPotentialDuplicatesAsync(
        IReadOnlyList<string> normalizedPhones,
        string? normalizedTin,
        Guid? excludeClientId = null,
        CancellationToken cancellationToken = default)
    {
        var phonesArray = normalizedPhones.ToArray();
        var query = db.Clients.AsNoTracking();
        if (excludeClientId is { } excluded)
        {
            query = query.Where(c => c.Id != excluded);
        }

        if (phonesArray.Length > 0 && normalizedTin is not null)
        {
            var tinLower = normalizedTin.ToLowerInvariant();
            query = query.Where(c =>
                c.NormalizedPhones.Any(p => phonesArray.Contains(p))
                || (c.Tin != null && c.Tin.ToLower() == tinLower));
        }
        else if (phonesArray.Length > 0)
        {
            query = query.Where(c => c.NormalizedPhones.Any(p => phonesArray.Contains(p)));
        }
        else if (normalizedTin is not null)
        {
            var tinLower = normalizedTin.ToLowerInvariant();
            query = query.Where(c => c.Tin != null && c.Tin.ToLower() == tinLower);
        }
        else
        {
            return [];
        }

        return await query.OrderBy(c => c.Name).ToListAsync(cancellationToken);
    }

    public async Task AddAsync(Client client, CancellationToken cancellationToken = default) =>
        await db.Clients.AddAsync(client, cancellationToken);
}
