using App.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace App.Data.Configurations;

public sealed class BoardTemplateConfiguration : IEntityTypeConfiguration<BoardTemplate>
{
    public void Configure(EntityTypeBuilder<BoardTemplate> builder)
    {
        builder.ToTable("BoardTemplates");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.Name).IsRequired().HasMaxLength(100);
        builder.Property(x => x.Description).HasMaxLength(500);
        builder.Property(x => x.Icon).IsRequired().HasMaxLength(64);
        builder.Property(x => x.AccentColor).IsRequired().HasMaxLength(32);
        builder.Property(x => x.ColumnsJson).IsRequired().HasMaxLength(8000);
        builder.Property(x => x.LabelsJson).IsRequired().HasMaxLength(4000);
        builder.Property(x => x.CustomFieldsJson).IsRequired().HasMaxLength(8000);
        builder.Property(x => x.FeatureSettingsJson).HasMaxLength(4000);
        builder.Property(x => x.CreatedBy).IsRequired().HasMaxLength(256);
        builder.Property(x => x.ModifiedBy).IsRequired().HasMaxLength(256);

        builder.HasIndex(x => new { x.OwnerId, x.Name });

        builder
            .HasOne(x => x.Owner)
            .WithMany()
            .HasForeignKey(x => x.OwnerId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
