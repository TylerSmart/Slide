using App.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace App.Data.Configurations;

public sealed class CardChecklistConfiguration : IEntityTypeConfiguration<CardChecklist>
{
    public void Configure(EntityTypeBuilder<CardChecklist> builder)
    {
        builder.ToTable("CardChecklists");

        builder.HasKey(cl => cl.Id);
        builder.Property(cl => cl.Id).ValueGeneratedNever();

        builder.Property(cl => cl.Title).IsRequired().HasMaxLength(160);
        builder.Property(cl => cl.Position).IsRequired().HasMaxLength(128);
        builder.Property(cl => cl.CreatedBy).IsRequired().HasMaxLength(256);
        builder.Property(cl => cl.ModifiedBy).IsRequired().HasMaxLength(256);

        builder.HasIndex(cl => new { cl.CardId, cl.Position });

        builder
            .HasOne(cl => cl.Card)
            .WithMany(c => c.Checklists)
            .HasForeignKey(cl => cl.CardId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
