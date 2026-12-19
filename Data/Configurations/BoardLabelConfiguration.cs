using App.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace App.Data.Configurations;

public sealed class BoardLabelConfiguration : IEntityTypeConfiguration<BoardLabel>
{
    public void Configure(EntityTypeBuilder<BoardLabel> builder)
    {
        builder.ToTable("BoardLabels");

        builder.HasKey(l => l.Id);
        builder.Property(l => l.Id).ValueGeneratedNever();

        builder.Property(l => l.Name).IsRequired().HasMaxLength(60);
        builder.Property(l => l.Color).IsRequired().HasMaxLength(32);
        builder.Property(l => l.Position).HasDefaultValue(0);
        builder.Property(l => l.CreatedBy).IsRequired().HasMaxLength(256);
        builder.Property(l => l.ModifiedBy).IsRequired().HasMaxLength(256);

        builder.HasIndex(l => new { l.BoardId, l.Name }).IsUnique();
        builder.HasIndex(l => new { l.BoardId, l.Position });

        builder
            .HasOne(l => l.Board)
            .WithMany(b => b.Labels)
            .HasForeignKey(l => l.BoardId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
