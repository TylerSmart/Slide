using App.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace App.Data.Configurations;

public sealed class BoardFolderConfiguration : IEntityTypeConfiguration<BoardFolder>
{
    public void Configure(EntityTypeBuilder<BoardFolder> builder)
    {
        builder.ToTable("BoardFolders");

        builder.HasKey(f => f.Id);
        builder.Property(f => f.Id).ValueGeneratedNever();

        builder.Property(f => f.Name).IsRequired().HasMaxLength(100);
        builder.Property(f => f.Color).HasMaxLength(32);
        builder.Property(f => f.CreatedBy).IsRequired().HasMaxLength(256);
        builder.Property(f => f.ModifiedBy).IsRequired().HasMaxLength(256);

        builder.HasIndex(f => new { f.OwnerId, f.SortOrder });

        builder
            .HasOne(f => f.Owner)
            .WithMany(u => u.BoardFolders)
            .HasForeignKey(f => f.OwnerId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
