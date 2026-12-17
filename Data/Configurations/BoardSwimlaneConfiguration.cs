using App.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace App.Data.Configurations;

public sealed class BoardSwimlaneConfiguration : IEntityTypeConfiguration<BoardSwimlane>
{
    public void Configure(EntityTypeBuilder<BoardSwimlane> builder)
    {
        builder.ToTable("BoardSwimlanes");

        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();

        builder.Property(s => s.Title).IsRequired().HasMaxLength(120);
        builder.Property(s => s.Position).IsRequired().HasMaxLength(128);
        builder.Property(s => s.Color).HasMaxLength(32);
        builder.Property(s => s.CreatedBy).IsRequired().HasMaxLength(256);
        builder.Property(s => s.ModifiedBy).IsRequired().HasMaxLength(256);

        builder.HasIndex(s => new { s.BoardId, s.Position });

        builder
            .HasOne(s => s.Board)
            .WithMany(b => b.Swimlanes)
            .HasForeignKey(s => s.BoardId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
