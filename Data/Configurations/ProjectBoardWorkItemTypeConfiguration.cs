using App.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace App.Data.Configurations;

public sealed class ProjectBoardWorkItemTypeConfiguration
    : IEntityTypeConfiguration<ProjectBoardWorkItemType>
{
    public void Configure(EntityTypeBuilder<ProjectBoardWorkItemType> builder)
    {
        builder.ToTable("ProjectBoardWorkItemTypes");

        builder.HasKey(x => new { x.ProjectBoardId, x.WorkItemTypeId });

        builder
            .HasOne(x => x.ProjectBoard)
            .WithMany(b => b.FilteredWorkItemTypes)
            .HasForeignKey(x => x.ProjectBoardId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasOne(x => x.WorkItemType)
            .WithMany(t => t.ProjectBoardLinks)
            .HasForeignKey(x => x.WorkItemTypeId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
