using App.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace App.Data.Configurations;

public sealed class BoardCustomFieldConfiguration : IEntityTypeConfiguration<BoardCustomField>
{
    public void Configure(EntityTypeBuilder<BoardCustomField> builder)
    {
        builder.ToTable("BoardCustomFields");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.Name).IsRequired().HasMaxLength(80);
        builder.Property(x => x.OptionsJson).IsRequired().HasMaxLength(4000);
        builder.Property(x => x.Position).IsRequired().HasMaxLength(128);
        builder.Property(x => x.CreatedBy).IsRequired().HasMaxLength(256);
        builder.Property(x => x.ModifiedBy).IsRequired().HasMaxLength(256);

        builder.HasIndex(x => new { x.BoardId, x.Position });

        builder
            .HasOne(x => x.Board)
            .WithMany(b => b.CustomFields)
            .HasForeignKey(x => x.BoardId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
