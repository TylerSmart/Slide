using App.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace App.Data.Configurations;

public sealed class ProjectBoardConfiguration : IEntityTypeConfiguration<ProjectBoard>
{
    public void Configure(EntityTypeBuilder<ProjectBoard> builder)
    {
        builder.ToTable("ProjectBoards");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.Name).IsRequired().HasMaxLength(120);
        builder.Property(x => x.Description).HasMaxLength(500);
        builder.Property(x => x.Icon).IsRequired().HasMaxLength(64);
        builder.Property(x => x.Position).IsRequired().HasMaxLength(128);
        builder.Property(x => x.CreatedBy).IsRequired().HasMaxLength(256);
        builder.Property(x => x.ModifiedBy).IsRequired().HasMaxLength(256);

        builder.HasIndex(x => new { x.BoardId, x.Name }).IsUnique();
        builder.HasIndex(x => new { x.BoardId, x.Position });

        builder
            .HasOne(x => x.Board)
            .WithMany(b => b.ProjectBoards)
            .HasForeignKey(x => x.BoardId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
