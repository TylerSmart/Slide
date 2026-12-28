using App.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace App.Data.Configurations;

public sealed class CardActivityConfiguration : IEntityTypeConfiguration<CardActivity>
{
    public void Configure(EntityTypeBuilder<CardActivity> builder)
    {
        builder.ToTable("CardActivities");

        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();

        builder.Property(a => a.Summary).IsRequired().HasMaxLength(500);

        builder.Property(a => a.ChangesJson);

        builder.Property(a => a.ClientAttribution).HasMaxLength(200);

        builder.HasIndex(a => new { a.CardId, a.OccurredAt });
        builder.HasIndex(a => new { a.BoardId, a.OccurredAt });

        builder
            .HasOne(a => a.Board)
            .WithMany(b => b.Activities)
            .HasForeignKey(a => a.BoardId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasOne(a => a.Card)
            .WithMany(c => c.Activities)
            .HasForeignKey(a => a.CardId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne(a => a.ActorUser)
            .WithMany()
            .HasForeignKey(a => a.ActorUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
