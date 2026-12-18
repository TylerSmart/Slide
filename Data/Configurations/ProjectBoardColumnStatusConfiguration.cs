using App.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace App.Data.Configurations;

public sealed class ProjectBoardColumnStatusConfiguration
    : IEntityTypeConfiguration<ProjectBoardColumnStatus>
{
    public void Configure(EntityTypeBuilder<ProjectBoardColumnStatus> builder)
    {
        builder.ToTable("ProjectBoardColumnStatuses");

        builder.HasKey(x => new { x.ProjectBoardColumnId, x.StatusColumnId });

        builder
            .HasOne(x => x.ProjectBoardColumn)
            .WithMany(c => c.MappedStatuses)
            .HasForeignKey(x => x.ProjectBoardColumnId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasOne(x => x.StatusColumn)
            .WithMany()
            .HasForeignKey(x => x.StatusColumnId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
