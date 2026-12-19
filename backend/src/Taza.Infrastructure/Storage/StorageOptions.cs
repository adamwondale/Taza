namespace Taza.Infrastructure.Storage;

public sealed class StorageOptions
{
    public const string SectionName = "Storage";

    public string Endpoint { get; set; } = "http://localhost:9000";

    public string AccessKey { get; set; } = "taza_storage";

    public string SecretKey { get; set; } = "taza_storage_pw";

    public string Bucket { get; set; } = "taza-files";
}
