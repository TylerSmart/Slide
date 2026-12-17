namespace App.Core.Boards;

public interface IBoardSharingService
{
    Task<IReadOnlyList<BoardMemberDetailDto>> ListMembersAsync(
        Guid userId,
        Guid boardId,
        CancellationToken cancellationToken = default
    );

    Task<BoardMemberDetailDto> AddMemberAsync(
        Guid userId,
        Guid boardId,
        AddBoardMemberRequest request,
        CancellationToken cancellationToken = default
    );

    Task<BoardMemberDetailDto> UpdateMemberRoleAsync(
        Guid userId,
        Guid boardId,
        Guid targetUserId,
        UpdateBoardMemberRoleRequest request,
        CancellationToken cancellationToken = default
    );

    Task RemoveMemberAsync(
        Guid userId,
        Guid boardId,
        Guid targetUserId,
        CancellationToken cancellationToken = default
    );

    Task<BoardShareLinkDto?> GetShareLinkAsync(
        Guid userId,
        Guid boardId,
        CancellationToken cancellationToken = default
    );

    Task<BoardShareLinkDto> UpsertShareLinkAsync(
        Guid userId,
        Guid boardId,
        UpsertBoardShareLinkRequest request,
        CancellationToken cancellationToken = default
    );

    Task<BoardShareLinkDto> RotateShareLinkAsync(
        Guid userId,
        Guid boardId,
        CancellationToken cancellationToken = default
    );

    Task RevokeShareLinkAsync(
        Guid userId,
        Guid boardId,
        CancellationToken cancellationToken = default
    );

    Task<PublicBoardDto> GetPublicBoardAsync(
        string token,
        CancellationToken cancellationToken = default
    );

    Task<Guid?> ResolvePublicShareBoardIdAsync(
        string token,
        CancellationToken cancellationToken = default
    );

    Task<bool> CanAccessBoardAsync(
        Guid userId,
        Guid boardId,
        CancellationToken cancellationToken = default
    );
}
