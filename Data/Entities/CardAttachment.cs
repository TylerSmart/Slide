namespace App.Data.Entities;

public sealed class CardAttachment : IAuditable
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid BoardId { get; set; }

    public Guid CardId { get; set; }

    public Guid UploadedByUserId { get; set; }

    public string OriginalFileName { get; set; } = string.Empty;

    public string ContentType { get; set; } = "application/octet-stream";

    public long ByteSize { get; set; }

    public string StorageKey { get; set; } = string.Empty;

    public string? ThumbnailStorageKey { get; set; }

    public bool IsImage { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public string CreatedBy { get; set; } = "System";

    public DateTimeOffset ModifiedAt { get; set; }

    public string ModifiedBy { get; set; } = "System";

    public Board Board { get; set; } = null!;

    public Card Card { get; set; } = null!;

    public User UploadedByUser { get; set; } = null!;
}
