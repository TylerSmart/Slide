using App.Core.Boards;
using App.Core.Cards;

namespace App.Core.Templates;

public interface ITemplateService
{
    Task<IReadOnlyList<BoardTemplateDto>> ListBoardTemplatesAsync(
        Guid userId,
        CancellationToken cancellationToken = default
    );

    Task<BoardTemplateDto> SaveBoardAsTemplateAsync(
        Guid userId,
        Guid boardId,
        SaveBoardAsTemplateRequest request,
        CancellationToken cancellationToken = default
    );

    Task<BoardDetailDto> CreateBoardFromTemplateAsync(
        Guid userId,
        CreateBoardFromTemplateRequest request,
        CancellationToken cancellationToken = default
    );

    Task DeleteBoardTemplateAsync(
        Guid userId,
        Guid templateId,
        CancellationToken cancellationToken = default
    );

    Task<IReadOnlyList<CardTemplateDto>> ListCardTemplatesAsync(
        Guid userId,
        Guid boardId,
        CancellationToken cancellationToken = default
    );

    Task<CardTemplateDto> CreateCardTemplateAsync(
        Guid userId,
        Guid boardId,
        CreateCardTemplateRequest request,
        CancellationToken cancellationToken = default
    );

    Task<CardTemplateDto> UpdateCardTemplateAsync(
        Guid userId,
        Guid boardId,
        Guid templateId,
        UpdateCardTemplateRequest request,
        CancellationToken cancellationToken = default
    );

    Task DeleteCardTemplateAsync(
        Guid userId,
        Guid boardId,
        Guid templateId,
        CancellationToken cancellationToken = default
    );

    Task<CardDetailDto> InstantiateCardTemplateAsync(
        Guid userId,
        Guid boardId,
        Guid templateId,
        InstantiateCardTemplateRequest request,
        CancellationToken cancellationToken = default
    );
}
