namespace App.Data.Entities;

public sealed class BoardFolder : IAuditable
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid OwnerId { get; set; }

    public string Name { get; set; } = string.Empty;

    public string? Color { get; set; }

    public int SortOrder { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public string CreatedBy { get; set; } = "System";

    public DateTimeOffset ModifiedAt { get; set; }

    public string ModifiedBy { get; set; } = "System";

    public User Owner { get; set; } = null!;

    public ICollection<BoardMember> Memberships { get; set; } = new List<BoardMember>();
}
