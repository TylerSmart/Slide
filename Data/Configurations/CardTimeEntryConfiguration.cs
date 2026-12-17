using App.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace App.Data.Configurations;

public sealed class CardTimeEntryConfiguration : IEntityTypeConfiguration<CardTimeEntry>
{
    public void Configure(EntityTypeBuilder<CardTimeEntry> builder)
    {
        builder.ToTable("CardTimeEntries");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.Note).HasMaxLength(500);
        builder.Property(x => x.CreatedBy).IsRequired().HasMaxLength(256);
        builder.Property(x => x.ModifiedBy).IsRequired().HasMaxLength(256);

        builder.HasIndex(x => new { x.BoardId, x.CardId });
        builder.HasIndex(x => new { x.UserId, x.EndedAt });

        builder
            .HasOne(x => x.Board)
            .WithMany(b => b.TimeEntries)
            .HasForeignKey(x => x.BoardId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasOne(x => x.Card)
            .WithMany(c => c.TimeEntries)
            .HasForeignKey(x => x.CardId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne(x => x.User)
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
