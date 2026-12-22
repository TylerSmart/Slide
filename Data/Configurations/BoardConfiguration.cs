using App.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace App.Data.Configurations;

public sealed class BoardConfiguration : IEntityTypeConfiguration<Board>
{
    public void Configure(EntityTypeBuilder<Board> builder)
    {
        builder.ToTable("Boards");

        builder.HasKey(b => b.Id);
        builder.Property(b => b.Id).ValueGeneratedNever();

        builder.Property(b => b.Title).IsRequired().HasMaxLength(160);
        builder.Property(b => b.Description).HasMaxLength(2000);
        builder.Property(b => b.KeyPrefix).IsRequired().HasMaxLength(10);
        builder.Property(b => b.NextCardNumber).IsRequired().HasDefaultValue(1);
        builder.Property(b => b.Icon).IsRequired().HasMaxLength(64);
        builder.Property(b => b.AccentColor).IsRequired().HasMaxLength(32);
        builder.Property(b => b.BackgroundValue).HasMaxLength(500);
        builder.Property(b => b.FeatureSettingsJson).HasMaxLength(4000);
        builder.Property(b => b.TimeZoneId).HasMaxLength(100);
        builder.Property(b => b.CreatedBy).IsRequired().HasMaxLength(256);
        builder.Property(b => b.ModifiedBy).IsRequired().HasMaxLength(256);

        builder.HasIndex(b => new { b.OwnerId, b.IsArchived });

        builder
            .HasOne(b => b.Owner)
            .WithMany(u => u.OwnedBoards)
            .HasForeignKey(b => b.OwnerId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
