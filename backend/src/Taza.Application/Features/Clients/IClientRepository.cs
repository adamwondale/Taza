using Taza.Domain.Clients;

namespace Taza.Application.Features.Clients;

public interface IClientRepository
{
    Task<Client?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<(IReadOnlyList<Client> Items, int Total)> ListAsync(
        string? query,
        ClientType? type,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Client>> FindPotentialDuplicatesAsync(
        IReadOnlyList<string> normalizedPhones,
        string? normalizedTin,
        Guid? excludeClientId = null,
        CancellationToken cancellationToken = default);

    Task AddAsync(Client client, CancellationToken cancellationToken = default);
}
