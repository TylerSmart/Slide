using App.Core.Boards;

namespace App.Data.Entities;

public sealed class BoardMember : IAuditable
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid BoardId { get; set; }

    public Guid UserId { get; set; }

    public BoardRole Role { get; set; } = BoardRole.Editor;

    public bool IsFavorite { get; set; }

    public Guid? FolderId { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public string CreatedBy { get; set; } = "System";

    public DateTimeOffset ModifiedAt { get; set; }

    public string ModifiedBy { get; set; } = "System";

    public Board Board { get; set; } = null!;

    public User User { get; set; } = null!;

    public BoardFolder? Folder { get; set; }
}
