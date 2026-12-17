using App.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace App.Data.Configurations;

public sealed class BoardShareLinkConfiguration : IEntityTypeConfiguration<BoardShareLink>
{
    public void Configure(EntityTypeBuilder<BoardShareLink> builder)
    {
        builder.ToTable("BoardShareLinks");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.Token).IsRequired().HasMaxLength(128);
        builder.Property(x => x.CreatedBy).IsRequired().HasMaxLength(256);
        builder.Property(x => x.ModifiedBy).IsRequired().HasMaxLength(256);

        builder.HasIndex(x => x.BoardId).IsUnique();
        builder.HasIndex(x => x.Token).IsUnique();

        builder
            .HasOne(x => x.Board)
            .WithOne(b => b.ShareLink)
            .HasForeignKey<BoardShareLink>(x => x.BoardId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
