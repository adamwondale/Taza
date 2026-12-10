namespace Taza.Domain.Common;

public sealed record DomainError(
    string Code,
    string Message,
    IReadOnlyDictionary<string, string[]>? Errors = null);
