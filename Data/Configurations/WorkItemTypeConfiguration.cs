using App.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace App.Data.Configurations;

public sealed class WorkItemTypeConfiguration : IEntityTypeConfiguration<WorkItemType>
{
    public void Configure(EntityTypeBuilder<WorkItemType> builder)
    {
        builder.ToTable("WorkItemTypes");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.Name).IsRequired().HasMaxLength(80);
        builder.Property(x => x.Icon).IsRequired().HasMaxLength(64);
        builder.Property(x => x.Color).IsRequired().HasMaxLength(32);
        builder.Property(x => x.Description).HasMaxLength(500);
        builder.Property(x => x.Position).IsRequired().HasMaxLength(128);
        builder.Property(x => x.CreatedBy).IsRequired().HasMaxLength(256);
        builder.Property(x => x.ModifiedBy).IsRequired().HasMaxLength(256);

        builder.HasIndex(x => new { x.BoardId, x.Name }).IsUnique();
        builder.HasIndex(x => new { x.BoardId, x.Position });

        builder
            .HasOne(x => x.Board)
            .WithMany(b => b.WorkItemTypes)
            .HasForeignKey(x => x.BoardId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
