using App.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace App.Data.Configurations;

public sealed class CardChecklistItemConfiguration : IEntityTypeConfiguration<CardChecklistItem>
{
    public void Configure(EntityTypeBuilder<CardChecklistItem> builder)
    {
        builder.ToTable("CardChecklistItems");

        builder.HasKey(ci => ci.Id);
        builder.Property(ci => ci.Id).ValueGeneratedNever();

        builder.Property(ci => ci.Title).IsRequired().HasMaxLength(300);
        builder.Property(ci => ci.Position).IsRequired().HasMaxLength(128);
        builder.Property(ci => ci.CreatedBy).IsRequired().HasMaxLength(256);
        builder.Property(ci => ci.ModifiedBy).IsRequired().HasMaxLength(256);

        builder.HasIndex(ci => new { ci.ChecklistId, ci.Position });

        builder
            .HasOne(ci => ci.Checklist)
            .WithMany(cl => cl.Items)
            .HasForeignKey(ci => ci.ChecklistId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasOne(ci => ci.Assignee)
            .WithMany()
            .HasForeignKey(ci => ci.AssigneeId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
