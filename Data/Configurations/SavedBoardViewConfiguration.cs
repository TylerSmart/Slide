using App.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace App.Data.Configurations;

public sealed class SavedBoardViewConfiguration : IEntityTypeConfiguration<SavedBoardView>
{
    public void Configure(EntityTypeBuilder<SavedBoardView> builder)
    {
        builder.ToTable("SavedBoardViews");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.Name).IsRequired().HasMaxLength(100);
        builder.Property(x => x.ViewMode).IsRequired().HasMaxLength(24);
        builder.Property(x => x.FilterJson).IsRequired().HasMaxLength(4000);
        builder.Property(x => x.IsDefault).HasDefaultValue(false);
        builder.Property(x => x.CreatedBy).IsRequired().HasMaxLength(256);
        builder.Property(x => x.ModifiedBy).IsRequired().HasMaxLength(256);

        builder.HasIndex(x => new
        {
            x.BoardId,
            x.CreatedByUserId,
            x.IsShared,
        });

        builder
            .HasOne(x => x.Board)
            .WithMany(b => b.SavedViews)
            .HasForeignKey(x => x.BoardId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasOne(x => x.CreatedByUser)
            .WithMany()
            .HasForeignKey(x => x.CreatedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
