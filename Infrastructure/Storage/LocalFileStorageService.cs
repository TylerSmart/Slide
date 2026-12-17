using App.Core.Exceptions;
using App.Core.Storage;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.Processing;

namespace App.Infrastructure.Storage;

public sealed class LocalFileStorageService(
    IOptions<StorageOptions> options,
    ILogger<LocalFileStorageService> logger
) : IFileStorageService
{
    private static readonly HashSet<string> RasterContentTypes = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        "image/png",
        "image/jpeg",
        "image/jpg",
        "image/webp",
        "image/gif",
        "image/bmp",
    };

    private static readonly HashSet<string> RasterExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".png",
        ".jpg",
        ".jpeg",
        ".webp",
        ".gif",
        ".bmp",
    };

    public async Task<StoredFileResult> SaveAsync(
        Guid boardId,
        Guid cardId,
        Guid attachmentId,
        string originalFileName,
        string? contentType,
        Stream content,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(content);

        var maxBytes =
            options.Value.MaxFileSizeBytes > 0 ? options.Value.MaxFileSizeBytes : 26_214_400;

        await using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        long totalBytes = 0;
        int read;
        while ((read = await content.ReadAsync(chunk, cancellationToken)) > 0)
        {
            totalBytes += read;
            if (totalBytes > maxBytes)
            {
                throw new DomainValidationException(
                    $"Uploaded file exceeds the maximum allowed size of {maxBytes / (1024 * 1024)} MB.",
                    "File too large"
                );
            }

            await buffer.WriteAsync(chunk.AsMemory(0, read), cancellationToken);
        }

        if (totalBytes == 0)
        {
            throw new DomainValidationException("Uploaded file cannot be empty.", "Empty file");
        }

        var safeExtension = SanitizeExtension(originalFileName);
        var normalizedContentType = NormalizeContentType(contentType, safeExtension);

        var relativeDir = Path.Combine(
            "boards",
            boardId.ToString("D"),
            "cards",
            cardId.ToString("D")
        );
        var targetFileName = $"{attachmentId:D}{safeExtension}";
        var storageKey = $"boards/{boardId:D}/cards/{cardId:D}/{targetFileName}";

        var rootPath = GetRootPath();
        var fullDir = Path.Combine(rootPath, relativeDir);
        Directory.CreateDirectory(fullDir);

        var fullFilePath = ResolveSafePath(storageKey);
        buffer.Position = 0;
        await using (
            var fileStream = new FileStream(
                fullFilePath,
                FileMode.Create,
                FileAccess.Write,
                FileShare.None,
                81920,
                useAsync: true
            )
        )
        {
            await buffer.CopyToAsync(fileStream, cancellationToken);
        }

        var isImage = false;
        string? thumbnailStorageKey = null;

        if (
            RasterContentTypes.Contains(normalizedContentType)
            || RasterExtensions.Contains(safeExtension)
        )
        {
            var thumbKey = $"boards/{boardId:D}/cards/{cardId:D}/{attachmentId:D}_thumb.webp";
            var thumbFullPath = ResolveSafePath(thumbKey);
            try
            {
                buffer.Position = 0;
                using var image = await Image.LoadAsync(buffer, cancellationToken);
                image.Mutate(ctx =>
                    ctx.Resize(
                        new ResizeOptions { Mode = ResizeMode.Max, Size = new Size(640, 480) }
                    )
                );
                await using var thumbStream = new FileStream(
                    thumbFullPath,
                    FileMode.Create,
                    FileAccess.Write,
                    FileShare.None,
                    81920,
                    useAsync: true
                );
                await image.SaveAsWebpAsync(
                    thumbStream,
                    new WebpEncoder { Quality = 82 },
                    cancellationToken
                );
                isImage = true;
                thumbnailStorageKey = thumbKey;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(
                    ex,
                    "Uploaded image '{FileName}' could not be decoded as a raster image; storing as binary attachment.",
                    originalFileName
                );
                TryDeleteFile(thumbFullPath);
            }
        }

        return new StoredFileResult(
            storageKey,
            normalizedContentType,
            totalBytes,
            isImage,
            thumbnailStorageKey
        );
    }

    public Task<Stream?> OpenReadAsync(
        string storageKey,
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(storageKey))
        {
            return Task.FromResult<Stream?>(null);
        }

        var fullPath = ResolveSafePath(storageKey);
        if (!File.Exists(fullPath))
        {
            return Task.FromResult<Stream?>(null);
        }

        Stream stream = new FileStream(
            fullPath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            81920,
            useAsync: true
        );
        return Task.FromResult<Stream?>(stream);
    }

    public Task DeleteAsync(
        string storageKey,
        string? thumbnailStorageKey = null,
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!string.IsNullOrWhiteSpace(storageKey))
        {
            TryDeleteFile(ResolveSafePath(storageKey));
        }

        if (!string.IsNullOrWhiteSpace(thumbnailStorageKey))
        {
            TryDeleteFile(ResolveSafePath(thumbnailStorageKey));
        }

        return Task.CompletedTask;
    }

    private string GetRootPath()
    {
        var configured = options.Value.UploadsPath;
        var path = string.IsNullOrWhiteSpace(configured) ? "/data/uploads" : configured.Trim();
        return Path.GetFullPath(path);
    }

    private string ResolveSafePath(string storageKey)
    {
        var rootPath = GetRootPath();
        var rootWithSep = rootPath.EndsWith(Path.DirectorySeparatorChar)
            ? rootPath
            : rootPath + Path.DirectorySeparatorChar;

        var relative = storageKey
            .Replace('/', Path.DirectorySeparatorChar)
            .TrimStart(Path.DirectorySeparatorChar);
        var combined = Path.GetFullPath(Path.Combine(rootPath, relative));

        if (!combined.StartsWith(rootWithSep, StringComparison.OrdinalIgnoreCase))
        {
            throw new DomainValidationException(
                "Invalid storage key path.",
                "Invalid storage path"
            );
        }

        return combined;
    }

    private static string SanitizeExtension(string originalFileName)
    {
        var fileName = Path.GetFileName(originalFileName ?? string.Empty);
        var ext = Path.GetExtension(fileName);
        if (string.IsNullOrWhiteSpace(ext) || ext.Length > 11)
        {
            return ".bin";
        }

        var lower = ext.ToLowerInvariant();
        foreach (var ch in lower.AsSpan(1))
        {
            if (ch is not ((>= 'a' and <= 'z') or (>= '0' and <= '9')))
            {
                return ".bin";
            }
        }

        return lower;
    }

    private static string NormalizeContentType(string? contentType, string safeExtension)
    {
        if (!string.IsNullOrWhiteSpace(contentType))
        {
            var trimmed = contentType.Trim().Split(';')[0].Trim().ToLowerInvariant();
            if (trimmed.Length > 0 && trimmed.Length <= 128 && trimmed.Contains('/'))
            {
                return trimmed;
            }
        }

        return safeExtension switch
        {
            ".png" => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".webp" => "image/webp",
            ".gif" => "image/gif",
            ".bmp" => "image/bmp",
            ".pdf" => "application/pdf",
            ".txt" or ".log" => "text/plain",
            ".md" => "text/markdown",
            ".json" => "application/json",
            ".csv" => "text/csv",
            _ => "application/octet-stream",
        };
    }

    private static void TryDeleteFile(string fullPath)
    {
        try
        {
            if (File.Exists(fullPath))
            {
                File.Delete(fullPath);
            }
        }
        catch (DirectoryNotFoundException) { }
        catch (FileNotFoundException) { }
    }
}
