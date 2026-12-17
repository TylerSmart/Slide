using App.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace App.Data.Configurations;

public sealed class CardTemplateConfiguration : IEntityTypeConfiguration<CardTemplate>
{
    public void Configure(EntityTypeBuilder<CardTemplate> builder)
    {
        builder.ToTable("CardTemplates");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.Name).IsRequired().HasMaxLength(100);
        builder.Property(x => x.TitlePattern).IsRequired().HasMaxLength(300);
        builder.Property(x => x.DescriptionMarkdown).HasMaxLength(20000);
        builder.Property(x => x.StoryPoints).HasPrecision(10, 2);
        builder.Property(x => x.CoverColor).HasMaxLength(32);
        builder.Property(x => x.LabelIdsJson).IsRequired().HasMaxLength(2000);
        builder.Property(x => x.ChecklistsJson).IsRequired().HasMaxLength(8000);
        builder.Property(x => x.CreatedBy).IsRequired().HasMaxLength(256);
        builder.Property(x => x.ModifiedBy).IsRequired().HasMaxLength(256);

        builder.HasIndex(x => new { x.BoardId, x.Name });

        builder
            .HasOne(x => x.Board)
            .WithMany(b => b.CardTemplates)
            .HasForeignKey(x => x.BoardId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
