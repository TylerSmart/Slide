using App.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace App.Data.Configurations;

public sealed class CardCustomFieldValueConfiguration
    : IEntityTypeConfiguration<CardCustomFieldValue>
{
    public void Configure(EntityTypeBuilder<CardCustomFieldValue> builder)
    {
        builder.ToTable("CardCustomFieldValues");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.TextValue).HasMaxLength(2000);
        builder.Property(x => x.NumberValue).HasPrecision(18, 4);
        builder.Property(x => x.CreatedBy).IsRequired().HasMaxLength(256);
        builder.Property(x => x.ModifiedBy).IsRequired().HasMaxLength(256);

        builder.HasIndex(x => new { x.CardId, x.CustomFieldId }).IsUnique();
        builder.HasIndex(x => new { x.BoardId, x.CustomFieldId });

        builder
            .HasOne(x => x.Board)
            .WithMany(b => b.CustomFieldValues)
            .HasForeignKey(x => x.BoardId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasOne(x => x.Card)
            .WithMany(c => c.CustomFieldValues)
            .HasForeignKey(x => x.CardId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne(x => x.CustomField)
            .WithMany(f => f.Values)
            .HasForeignKey(x => x.CustomFieldId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
