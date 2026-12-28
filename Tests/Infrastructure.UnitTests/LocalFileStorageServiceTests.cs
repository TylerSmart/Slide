using System.Text;
using App.Core.Exceptions;
using App.Core.Storage;
using App.Infrastructure.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace App.Infrastructure.UnitTests;

[TestClass]
public sealed class LocalFileStorageServiceTests
{
    private string _tempRoot = null!;

    [TestInitialize]
    public void Setup()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"slide-storage-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempRoot);
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }

    private LocalFileStorageService CreateService(long maxBytes = 1024 * 1024) =>
        new(
            Options.Create(
                new StorageOptions { UploadsPath = _tempRoot, MaxFileSizeBytes = maxBytes }
            ),
            NullLogger<LocalFileStorageService>.Instance
        );

    [TestMethod]
    public async Task SaveAsync_ExceedingMaxBytes_ThrowsAndCleansUpPartFile()
    {
        var service = CreateService(maxBytes: 128);
        var oversized = new byte[256];
        await using var stream = new MemoryStream(oversized);

        await Assert.ThrowsExactlyAsync<DomainValidationException>(() =>
            service.SaveAsync(
                Guid.NewGuid(),
                Guid.NewGuid(),
                Guid.NewGuid(),
                "big.txt",
                "text/plain",
                stream
            )
        );

        var leftOverParts = Directory.GetFiles(_tempRoot, "*.part", SearchOption.AllDirectories);
        Assert.IsEmpty(leftOverParts);
    }

    [TestMethod]
    public async Task SaveAsync_SpoofedPngOrHtmlMime_CoercesToOctetStream()
    {
        var service = CreateService();
        var htmlBytes = Encoding.UTF8.GetBytes("<html><script>alert(1)</script></html>");

        await using (var s1 = new MemoryStream(htmlBytes))
        {
            var res = await service.SaveAsync(
                Guid.NewGuid(),
                Guid.NewGuid(),
                Guid.NewGuid(),
                "evil.png",
                "image/png",
                s1
            );
            Assert.AreEqual("application/octet-stream", res.ContentType);
            Assert.IsFalse(res.IsImage);
            Assert.IsNull(res.ThumbnailStorageKey);
        }

        await using (var s2 = new MemoryStream(htmlBytes))
        {
            var res = await service.SaveAsync(
                Guid.NewGuid(),
                Guid.NewGuid(),
                Guid.NewGuid(),
                "page.html",
                "text/html",
                s2
            );
            Assert.AreEqual("application/octet-stream", res.ContentType);
            Assert.IsFalse(res.IsImage);
        }
    }

    [TestMethod]
    public async Task SaveAsync_ValidPng_CreatesThumbnail_AndDeletePrunesEmptyDirectories()
    {
        var service = CreateService();
        await using var pngStream = new MemoryStream();
        using (var img = new Image<Rgba32>(64, 48))
        {
            await img.SaveAsPngAsync(pngStream);
        }
        pngStream.Position = 0;

        var boardId = Guid.NewGuid();
        var cardId = Guid.NewGuid();
        var res = await service.SaveAsync(
            boardId,
            cardId,
            Guid.NewGuid(),
            "photo.png",
            "image/png",
            pngStream
        );

        Assert.AreEqual("image/png", res.ContentType);
        Assert.IsTrue(res.IsImage);
        Assert.IsNotNull(res.ThumbnailStorageKey);

        await service.DeleteAsync(res.StorageKey, res.ThumbnailStorageKey);

        Assert.IsTrue(Directory.Exists(_tempRoot));
        var remainingDirs = Directory.GetDirectories(_tempRoot, "*", SearchOption.AllDirectories);
        Assert.IsEmpty(remainingDirs);
    }

    [TestMethod]
    public async Task PruneStaleTempFilesAsync_RemovesOnlyOldPartFiles()
    {
        var service = CreateService();
        var oldPart = Path.Combine(_tempRoot, "old.part");
        var freshPart = Path.Combine(_tempRoot, "fresh.part");
        await File.WriteAllTextAsync(oldPart, "stale");
        await File.WriteAllTextAsync(freshPart, "new");
        File.SetLastWriteTimeUtc(oldPart, DateTime.UtcNow.AddHours(-30));

        var deleted = await service.PruneStaleTempFilesAsync(TimeSpan.FromHours(24));

        Assert.AreEqual(1, deleted);
        Assert.IsFalse(File.Exists(oldPart));
        Assert.IsTrue(File.Exists(freshPart));
    }
}
