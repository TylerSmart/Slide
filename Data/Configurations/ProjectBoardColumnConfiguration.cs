using App.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace App.Data.Configurations;

public sealed class ProjectBoardColumnConfiguration : IEntityTypeConfiguration<ProjectBoardColumn>
{
    public void Configure(EntityTypeBuilder<ProjectBoardColumn> builder)
    {
        builder.ToTable("ProjectBoardColumns");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.Title).IsRequired().HasMaxLength(120);
        builder.Property(x => x.Position).IsRequired().HasMaxLength(128);
        builder.Property(x => x.CreatedBy).IsRequired().HasMaxLength(256);
        builder.Property(x => x.ModifiedBy).IsRequired().HasMaxLength(256);

        builder.HasIndex(x => new { x.ProjectBoardId, x.Position });

        builder
            .HasOne(x => x.ProjectBoard)
            .WithMany(b => b.Columns)
            .HasForeignKey(x => x.ProjectBoardId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
