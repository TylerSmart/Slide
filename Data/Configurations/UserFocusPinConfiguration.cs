using App.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace App.Data.Configurations;

public sealed class UserFocusPinConfiguration : IEntityTypeConfiguration<UserFocusPin>
{
    public void Configure(EntityTypeBuilder<UserFocusPin> builder)
    {
        builder.ToTable("UserFocusPins");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.PinDate).IsRequired();
        builder.Property(x => x.SortOrder).HasDefaultValue(0);
        builder.Property(x => x.CreatedBy).IsRequired().HasMaxLength(256);
        builder.Property(x => x.ModifiedBy).IsRequired().HasMaxLength(256);

        builder
            .HasIndex(x => new
            {
                x.UserId,
                x.CardId,
                x.PinDate,
            })
            .IsUnique();
        builder.HasIndex(x => new
        {
            x.UserId,
            x.PinDate,
            x.SortOrder,
        });

        builder
            .HasOne(x => x.User)
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne(x => x.Card)
            .WithMany()
            .HasForeignKey(x => x.CardId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
