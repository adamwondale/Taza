using Microsoft.EntityFrameworkCore;
using Taza.Application.Features.Orders;

namespace Taza.Infrastructure.Persistence;

internal sealed class PostgresOrderYearSequence(TazaDbContext db) : IOrderYearSequence
{
    public async Task<long> NextAsync(int year, CancellationToken cancellationToken = default)
    {
        if (year is < 2000 or > 9999)
        {
            throw new ArgumentOutOfRangeException(nameof(year), year, "Order year must be between 2000 and 9999.");
        }

        var sequenceName = $"order_no_seq_{year:D4}";
#pragma warning disable EF1002 // sequenceName is strictly derived from a validated 4-digit integer year (2000..9999).
        var createSql = $"CREATE SEQUENCE IF NOT EXISTS {sequenceName} START WITH 1 INCREMENT BY 1";
        await db.Database.ExecuteSqlRawAsync(createSql, cancellationToken);
#pragma warning restore EF1002

        return await db.Database
            .SqlQuery<long>($"SELECT nextval({sequenceName}::regclass) AS \"Value\"")
            .SingleAsync(cancellationToken);
    }
}
