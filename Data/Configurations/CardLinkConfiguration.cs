using App.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace App.Data.Configurations;

public sealed class CardLinkConfiguration : IEntityTypeConfiguration<CardLink>
{
    public void Configure(EntityTypeBuilder<CardLink> builder)
    {
        builder.ToTable("CardLinks");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.CreatedBy).IsRequired().HasMaxLength(256);
        builder.Property(x => x.ModifiedBy).IsRequired().HasMaxLength(256);

        builder
            .HasIndex(x => new
            {
                x.SourceCardId,
                x.TargetCardId,
                x.LinkType,
            })
            .IsUnique();
        builder.HasIndex(x => new { x.BoardId, x.SourceCardId });
        builder.HasIndex(x => new { x.BoardId, x.TargetCardId });

        builder
            .HasOne(x => x.Board)
            .WithMany(b => b.CardLinks)
            .HasForeignKey(x => x.BoardId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasOne(x => x.SourceCard)
            .WithMany(c => c.OutgoingLinks)
            .HasForeignKey(x => x.SourceCardId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne(x => x.TargetCard)
            .WithMany(c => c.IncomingLinks)
            .HasForeignKey(x => x.TargetCardId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne(x => x.CreatedByUser)
            .WithMany()
            .HasForeignKey(x => x.CreatedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
