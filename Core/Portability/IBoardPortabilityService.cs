using App.Core.Boards;

namespace App.Core.Portability;

public interface IBoardPortabilityService
{
    Task<BoardExportFileDto> ExportJsonAsync(
        Guid userId,
        Guid boardId,
        CancellationToken cancellationToken = default
    );

    Task<BoardExportFileDto> ExportCsvAsync(
        Guid userId,
        Guid boardId,
        CancellationToken cancellationToken = default
    );

    Task<BoardExportFileDto> ExportMarkdownAsync(
        Guid userId,
        Guid boardId,
        CancellationToken cancellationToken = default
    );

    Task<BoardExportBinaryFileDto> ExportZipAsync(
        Guid userId,
        Guid boardId,
        CancellationToken cancellationToken = default
    );

    Task<BoardDetailDto> ImportJsonAsync(
        Guid userId,
        ImportBoardJsonRequest request,
        CancellationToken cancellationToken = default
    );

    Task<BoardDetailDto> ImportZipAsync(
        Guid userId,
        Stream zipStream,
        string? titleOverride = null,
        string? keyPrefixOverride = null,
        Guid? folderId = null,
        CancellationToken cancellationToken = default
    );

    Task<CsvImportResultDto> ImportCsvAsync(
        Guid userId,
        Guid boardId,
        ImportBoardCsvRequest request,
        CancellationToken cancellationToken = default
    );
}
