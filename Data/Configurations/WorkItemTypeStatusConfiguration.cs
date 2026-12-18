using App.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace App.Data.Configurations;

public sealed class WorkItemTypeStatusConfiguration : IEntityTypeConfiguration<WorkItemTypeStatus>
{
    public void Configure(EntityTypeBuilder<WorkItemTypeStatus> builder)
    {
        builder.ToTable("WorkItemTypeStatuses");

        builder.HasKey(x => new { x.WorkItemTypeId, x.StatusColumnId });

        builder
            .HasOne(x => x.WorkItemType)
            .WithMany(t => t.AllowedStatuses)
            .HasForeignKey(x => x.WorkItemTypeId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasOne(x => x.StatusColumn)
            .WithMany()
            .HasForeignKey(x => x.StatusColumnId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
