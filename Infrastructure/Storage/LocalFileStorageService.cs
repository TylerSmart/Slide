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
    private const int MaxImageDimension = 16384;
    private const long MaxImagePixels = 50_000_000;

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

    private static readonly HashSet<string> DangerousActiveContentTypes = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        "text/html",
        "application/xhtml+xml",
        "image/svg+xml",
        "text/javascript",
        "application/javascript",
        "application/x-javascript",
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

        var safeExtension = SanitizeExtension(originalFileName);
        var declaredContentType = NormalizeContentType(contentType, safeExtension);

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
        var tempFilePath = $"{fullFilePath}.part";

        var header = new byte[16];
        var headerLength = 0;
        long totalBytes = 0;
        var chunk = new byte[65536];

        try
        {
            await using (
                var tempStream = new FileStream(
                    tempFilePath,
                    FileMode.Create,
                    FileAccess.Write,
                    FileShare.None,
                    65536,
                    useAsync: true
                )
            )
            {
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

                    if (headerLength < header.Length)
                    {
                        var toCopy = Math.Min(header.Length - headerLength, read);
                        Array.Copy(chunk, 0, header, headerLength, toCopy);
                        headerLength += toCopy;
                    }

                    await tempStream.WriteAsync(chunk.AsMemory(0, read), cancellationToken);
                }
            }

            if (totalBytes == 0)
            {
                throw new DomainValidationException("Uploaded file cannot be empty.", "Empty file");
            }

            File.Move(tempFilePath, fullFilePath, overwrite: true);
        }
        catch
        {
            TryDeleteFile(tempFilePath);
            throw;
        }

        var (effectiveContentType, verifiedRasterMagic) = SanitizeMimeByMagicBytes(
            declaredContentType,
            safeExtension,
            header.AsSpan(0, headerLength)
        );

        var isImage = false;
        string? thumbnailStorageKey = null;

        if (verifiedRasterMagic)
        {
            var thumbKey = $"boards/{boardId:D}/cards/{cardId:D}/{attachmentId:D}_thumb.webp";
            var thumbFullPath = ResolveSafePath(thumbKey);
            try
            {
                await using var identifyStream = new FileStream(
                    fullFilePath,
                    FileMode.Open,
                    FileAccess.Read,
                    FileShare.Read,
                    65536,
                    useAsync: true
                );
                var imageInfo = await Image.IdentifyAsync(identifyStream, cancellationToken);
                if (
                    imageInfo is null
                    || imageInfo.Width <= 0
                    || imageInfo.Height <= 0
                    || imageInfo.Width > MaxImageDimension
                    || imageInfo.Height > MaxImageDimension
                    || (long)imageInfo.Width * imageInfo.Height > MaxImagePixels
                )
                {
                    logger.LogWarning(
                        "Skipping thumbnail generation for '{FileName}' due to excessive dimensions ({Width}x{Height}).",
                        originalFileName,
                        imageInfo?.Width ?? 0,
                        imageInfo?.Height ?? 0
                    );
                }
                else
                {
                    identifyStream.Position = 0;
                    using var image = await Image.LoadAsync(identifyStream, cancellationToken);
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
                        65536,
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
            effectiveContentType,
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
            65536,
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

        string? parentDir = null;
        if (!string.IsNullOrWhiteSpace(storageKey))
        {
            var fullPath = ResolveSafePath(storageKey);
            parentDir = Path.GetDirectoryName(fullPath);
            TryDeleteFile(fullPath);
        }

        if (!string.IsNullOrWhiteSpace(thumbnailStorageKey))
        {
            var thumbPath = ResolveSafePath(thumbnailStorageKey);
            parentDir ??= Path.GetDirectoryName(thumbPath);
            TryDeleteFile(thumbPath);
        }

        if (!string.IsNullOrWhiteSpace(parentDir))
        {
            PruneEmptyAncestors(parentDir);
        }

        return Task.CompletedTask;
    }

    public Task<int> PruneStaleTempFilesAsync(
        TimeSpan maxAge,
        CancellationToken cancellationToken = default
    )
    {
        var rootPath = GetRootPath();
        if (!Directory.Exists(rootPath))
        {
            return Task.FromResult(0);
        }

        var cutoff = DateTime.UtcNow - maxAge;
        var deleted = 0;

        foreach (
            var partFile in Directory.EnumerateFiles(
                rootPath,
                "*.part",
                SearchOption.AllDirectories
            )
        )
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                if (File.GetLastWriteTimeUtc(partFile) < cutoff)
                {
                    File.Delete(partFile);
                    deleted++;
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        return Task.FromResult(deleted);
    }

    private static (string ContentType, bool IsVerifiedRaster) SanitizeMimeByMagicBytes(
        string declaredContentType,
        string safeExtension,
        ReadOnlySpan<byte> header
    )
    {
        if (DangerousActiveContentTypes.Contains(declaredContentType))
        {
            return ("application/octet-stream", false);
        }

        var detected = DetectMagicFormat(header);
        var claimsRaster =
            RasterContentTypes.Contains(declaredContentType)
            || RasterExtensions.Contains(safeExtension);
        var claimsPdf =
            string.Equals(
                declaredContentType,
                "application/pdf",
                StringComparison.OrdinalIgnoreCase
            ) || string.Equals(safeExtension, ".pdf", StringComparison.OrdinalIgnoreCase);

        if (claimsRaster)
        {
            return detected is "png" or "jpeg" or "gif" or "webp" or "bmp"
                ? (
                    detected switch
                    {
                        "png" => "image/png",
                        "jpeg" => "image/jpeg",
                        "gif" => "image/gif",
                        "webp" => "image/webp",
                        "bmp" => "image/bmp",
                        _ => "application/octet-stream",
                    },
                    true
                )
                : ("application/octet-stream", false);
        }

        if (claimsPdf && detected != "pdf")
        {
            return ("application/octet-stream", false);
        }

        if (detected is "png" or "jpeg" or "gif" or "webp" or "bmp")
        {
            return (
                detected switch
                {
                    "png" => "image/png",
                    "jpeg" => "image/jpeg",
                    "gif" => "image/gif",
                    "webp" => "image/webp",
                    "bmp" => "image/bmp",
                    _ => declaredContentType,
                },
                true
            );
        }

        return (declaredContentType, false);
    }

    private static string? DetectMagicFormat(ReadOnlySpan<byte> header)
    {
        if (
            header.Length >= 8
            && header[0] == 0x89
            && header[1] == 0x50
            && header[2] == 0x4E
            && header[3] == 0x47
            && header[4] == 0x0D
            && header[5] == 0x0A
            && header[6] == 0x1A
            && header[7] == 0x0A
        )
        {
            return "png";
        }

        if (header.Length >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF)
        {
            return "jpeg";
        }

        if (
            header.Length >= 6
            && header[0] == 0x47
            && header[1] == 0x49
            && header[2] == 0x46
            && header[3] == 0x38
            && (header[4] == 0x37 || header[4] == 0x39)
            && header[5] == 0x61
        )
        {
            return "gif";
        }

        if (
            header.Length >= 12
            && header[0] == 0x52
            && header[1] == 0x49
            && header[2] == 0x46
            && header[3] == 0x46
            && header[8] == 0x57
            && header[9] == 0x45
            && header[10] == 0x42
            && header[11] == 0x50
        )
        {
            return "webp";
        }

        if (header.Length >= 2 && header[0] == 0x42 && header[1] == 0x4D)
        {
            return "bmp";
        }

        if (
            header.Length >= 4
            && header[0] == 0x25
            && header[1] == 0x50
            && header[2] == 0x44
            && header[3] == 0x46
        )
        {
            return "pdf";
        }

        if (
            header.Length >= 4
            && header[0] == 0x50
            && header[1] == 0x4B
            && (header[2] == 0x03 || header[2] == 0x05 || header[2] == 0x07)
            && (header[3] == 0x04 || header[3] == 0x06 || header[3] == 0x08)
        )
        {
            return "zip";
        }

        return null;
    }

    private void PruneEmptyAncestors(string startDir)
    {
        var rootPath = GetRootPath().TrimEnd(Path.DirectorySeparatorChar);
        var current = Path.GetFullPath(startDir).TrimEnd(Path.DirectorySeparatorChar);

        for (var depth = 0; depth < 4; depth++)
        {
            if (
                string.Equals(current, rootPath, StringComparison.OrdinalIgnoreCase)
                || !current.StartsWith(
                    rootPath + Path.DirectorySeparatorChar,
                    StringComparison.OrdinalIgnoreCase
                )
            )
            {
                break;
            }

            try
            {
                if (
                    !Directory.Exists(current)
                    || Directory.EnumerateFileSystemEntries(current).Any()
                )
                {
                    break;
                }

                Directory.Delete(current);
                var parent = Path.GetDirectoryName(current);
                if (string.IsNullOrWhiteSpace(parent))
                {
                    break;
                }
                current = parent.TrimEnd(Path.DirectorySeparatorChar);
            }
            catch (IOException)
            {
                break;
            }
            catch (UnauthorizedAccessException)
            {
                break;
            }
        }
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
