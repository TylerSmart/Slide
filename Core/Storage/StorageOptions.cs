namespace App.Core.Storage;

public sealed class StorageOptions
{
    public const string SectionName = "Storage";

    public string UploadsPath { get; set; } = "/data/uploads";

    public long MaxFileSizeBytes { get; set; } = 26_214_400;
}
