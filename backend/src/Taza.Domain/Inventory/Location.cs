namespace Taza.Domain.Inventory;

public sealed class Location
{
    public const string Store2F = "STORE_2F";
    public const string Store6F = "STORE_6F";

    private Location()
    {
    }

    public Guid Id { get; private set; }

    public string Code { get; private set; } = string.Empty;

    public string NameEn { get; private set; } = string.Empty;

    public string NameAm { get; private set; } = string.Empty;

    public int Floor { get; private set; }

    public static Location Create(string code, string nameEn, string nameAm, int floor) => new()
    {
        Id = Guid.CreateVersion7(),
        Code = code.Trim().ToUpperInvariant(),
        NameEn = nameEn.Trim(),
        NameAm = nameAm.Trim(),
        Floor = floor,
    };
}
