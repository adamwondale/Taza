using Microsoft.EntityFrameworkCore;

namespace Taza.Infrastructure.Persistence;

public sealed class TazaDbContext(DbContextOptions<TazaDbContext> options) : DbContext(options);
