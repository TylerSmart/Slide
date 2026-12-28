namespace App.Core.Storage;

public sealed record StoredFileResult(
    string StorageKey,
    string ContentType,
    long ByteSize,
    bool IsImage,
    string? ThumbnailStorageKey
);

public interface IFileStorageService
{
    Task<StoredFileResult> SaveAsync(
        Guid boardId,
        Guid cardId,
        Guid attachmentId,
        string originalFileName,
        string? contentType,
        Stream content,
        CancellationToken cancellationToken = default
    );

    Task<Stream?> OpenReadAsync(string storageKey, CancellationToken cancellationToken = default);

    Task DeleteAsync(
        string storageKey,
        string? thumbnailStorageKey = null,
        CancellationToken cancellationToken = default
    );

    Task<int> PruneStaleTempFilesAsync(
        TimeSpan maxAge,
        CancellationToken cancellationToken = default
    ) => Task.FromResult(0);
}
