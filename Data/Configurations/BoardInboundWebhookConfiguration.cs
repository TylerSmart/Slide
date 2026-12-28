using App.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace App.Data.Configurations;

public sealed class BoardInboundWebhookConfiguration : IEntityTypeConfiguration<BoardInboundWebhook>
{
    public void Configure(EntityTypeBuilder<BoardInboundWebhook> builder)
    {
        builder.ToTable("BoardInboundWebhooks");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.Name).IsRequired().HasMaxLength(120);
        builder.Property(x => x.TokenHash).IsRequired().HasMaxLength(64);
        builder.Property(x => x.Secret).HasMaxLength(256);
        builder.Property(x => x.CreatedBy).IsRequired().HasMaxLength(256);
        builder.Property(x => x.ModifiedBy).IsRequired().HasMaxLength(256);

        builder.HasIndex(x => x.TokenHash).IsUnique();
        builder.HasIndex(x => new { x.BoardId, x.IsEnabled });

        builder
            .HasOne(x => x.Board)
            .WithMany(b => b.InboundWebhooks)
            .HasForeignKey(x => x.BoardId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasOne(x => x.TargetColumn)
            .WithMany()
            .HasForeignKey(x => x.TargetColumnId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
