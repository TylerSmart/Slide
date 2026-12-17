using System.Buffers.Binary;
using System.Text;
using App.Core.Exceptions;
using App.Core.Storage;
using App.Infrastructure.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace App.Infrastructure.UnitTests;

[TestClass]
public sealed class LocalFileStorageServiceTests
{
    private string _tempDir = string.Empty;
    private LocalFileStorageService _service = null!;

    [TestInitialize]
    public void Setup()
    {
        _tempDir = Path.Combine(
            Path.GetTempPath(),
            "slide-storage-tests",
            Guid.NewGuid().ToString("N")
        );
        _service = new LocalFileStorageService(
            Options.Create(
                new StorageOptions { UploadsPath = _tempDir, MaxFileSizeBytes = 2_000_000 }
            ),
            NullLogger<LocalFileStorageService>.Instance
        );
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    [TestMethod]
    public async Task SaveOpenDelete_TextFile_RoundTripsSafely()
    {
        var boardId = Guid.NewGuid();
        var cardId = Guid.NewGuid();
        var attachmentId = Guid.NewGuid();
        await using var ms = new MemoryStream(Encoding.UTF8.GetBytes("hello slide"));

        var stored = await _service.SaveAsync(
            boardId,
            cardId,
            attachmentId,
            "notes.txt",
            "text/plain",
            ms
        );

        Assert.IsFalse(stored.IsImage);
        Assert.IsNull(stored.ThumbnailStorageKey);
        Assert.AreEqual("text/plain", stored.ContentType);
        Assert.AreEqual(11, stored.ByteSize);

        await using (var opened = await _service.OpenReadAsync(stored.StorageKey))
        {
            Assert.IsNotNull(opened);
            using var reader = new StreamReader(opened, Encoding.UTF8);
            Assert.AreEqual("hello slide", await reader.ReadToEndAsync());
        }

        await _service.DeleteAsync(stored.StorageKey, stored.ThumbnailStorageKey);
        Assert.IsNull(await _service.OpenReadAsync(stored.StorageKey));
    }

    [TestMethod]
    public async Task SaveAsync_ValidRasterImage_CreatesWebpThumbnail()
    {
        var boardId = Guid.NewGuid();
        var cardId = Guid.NewGuid();
        var attachmentId = Guid.NewGuid();
        var bmpBytes = CreateBmpBytes(800, 600);
        await using var ms = new MemoryStream(bmpBytes);

        var stored = await _service.SaveAsync(
            boardId,
            cardId,
            attachmentId,
            "cover.bmp",
            "image/bmp",
            ms
        );

        Assert.IsTrue(stored.IsImage);
        Assert.IsNotNull(stored.ThumbnailStorageKey);
        Assert.IsTrue(stored.ThumbnailStorageKey.EndsWith("_thumb.webp", StringComparison.Ordinal));

        await using var thumb = await _service.OpenReadAsync(stored.ThumbnailStorageKey);
        Assert.IsNotNull(thumb);
        var header = new byte[12];
        var read = await thumb.ReadAsync(header);
        Assert.AreEqual(12, read);
        Assert.AreEqual("RIFF", Encoding.ASCII.GetString(header, 0, 4));
        Assert.AreEqual("WEBP", Encoding.ASCII.GetString(header, 8, 4));
    }

    [TestMethod]
    public async Task SaveAsync_CorruptImageBytes_FallsBackWithoutCrashing()
    {
        await using var ms = new MemoryStream("not-an-image"u8.ToArray());

        var stored = await _service.SaveAsync(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            "fake.png",
            "image/png",
            ms
        );

        Assert.IsFalse(stored.IsImage);
        Assert.IsNull(stored.ThumbnailStorageKey);
    }

    [TestMethod]
    public async Task SaveAsync_ExceedingMaxSize_ThrowsDomainValidationException()
    {
        var tooLarge = new byte[2_000_001];
        await using var ms = new MemoryStream(tooLarge);

        await Assert.ThrowsExactlyAsync<DomainValidationException>(() =>
            _service.SaveAsync(
                Guid.NewGuid(),
                Guid.NewGuid(),
                Guid.NewGuid(),
                "huge.bin",
                "application/octet-stream",
                ms
            )
        );
    }

    [TestMethod]
    public async Task OpenReadAsync_PathTraversal_ThrowsDomainValidationException()
    {
        await Assert.ThrowsExactlyAsync<DomainValidationException>(() =>
            _service.OpenReadAsync("../outside-secret.txt")
        );
    }

    private static byte[] CreateBmpBytes(int width, int height)
    {
        var rowStride = (width * 3 + 3) & ~3;
        var pixelSize = rowStride * height;
        var totalSize = 54 + pixelSize;
        var bytes = new byte[totalSize];

        bytes[0] = (byte)'B';
        bytes[1] = (byte)'M';
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(2, 4), totalSize);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(10, 4), 54);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(14, 4), 40);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(18, 4), width);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(22, 4), height);
        BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(26, 2), 1);
        BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(28, 2), 24);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(34, 4), pixelSize);

        return bytes;
    }
}
