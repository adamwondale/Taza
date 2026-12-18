using Taza.Domain.Clients;

namespace Taza.Application.Features.Clients;

public sealed class DuplicateClientChecker(IClientRepository clients)
{
    public async Task<IReadOnlyList<DuplicateClientMatch>> CheckAsync(
        IReadOnlyList<string>? phones,
        string? tin,
        Guid? excludeClientId = null,
        CancellationToken cancellationToken = default)
    {
        var normalizedPhones = (phones ?? [])
            .Select(PhoneNormalizer.Normalize)
            .Where(phone => phone is not null)
            .Select(phone => phone!)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        var normalizedTin = string.IsNullOrWhiteSpace(tin) ? null : tin.Trim();
        if (normalizedPhones.Length == 0 && normalizedTin is null)
        {
            return [];
        }

        var candidates = await clients.FindPotentialDuplicatesAsync(
            normalizedPhones,
            normalizedTin,
            excludeClientId,
            cancellationToken);

        var matches = new List<DuplicateClientMatch>();
        foreach (var candidate in candidates)
        {
            if (excludeClientId is { } excluded && candidate.Id == excluded)
            {
                continue;
            }

            if (normalizedPhones.Length > 0
                && candidate.NormalizedPhones.Any(p => normalizedPhones.Contains(p, StringComparer.Ordinal)))
            {
                matches.Add(new DuplicateClientMatch(candidate.Id, candidate.Name, "phone"));
            }

            if (normalizedTin is not null
                && string.Equals(candidate.Tin?.Trim(), normalizedTin, StringComparison.OrdinalIgnoreCase))
            {
                matches.Add(new DuplicateClientMatch(candidate.Id, candidate.Name, "tin"));
            }
        }

        return matches;
    }
}
