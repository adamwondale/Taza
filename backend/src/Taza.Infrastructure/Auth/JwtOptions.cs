namespace Taza.Infrastructure.Auth;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Issuer { get; set; } = "Taza";

    public string Audience { get; set; } = "Taza.Client";

    public string SigningKey { get; set; } = string.Empty;
}
