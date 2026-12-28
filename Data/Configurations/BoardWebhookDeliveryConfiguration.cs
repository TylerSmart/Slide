using App.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace App.Data.Configurations;

public sealed class BoardWebhookDeliveryConfiguration
    : IEntityTypeConfiguration<BoardWebhookDelivery>
{
    public void Configure(EntityTypeBuilder<BoardWebhookDelivery> builder)
    {
        builder.ToTable("BoardWebhookDeliveries");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.EventType).IsRequired().HasMaxLength(100);
        builder.Property(x => x.PayloadJson).IsRequired().HasMaxLength(32000);
        builder.Property(x => x.LastError).HasMaxLength(1000);

        builder.HasIndex(x => new { x.Status, x.NextAttemptAt });
        builder.HasIndex(x => new { x.WebhookId, x.CreatedAt });
        builder.HasIndex(x => new { x.BoardId, x.CreatedAt });

        builder
            .HasOne(x => x.Board)
            .WithMany()
            .HasForeignKey(x => x.BoardId)
            .OnDelete(DeleteBehavior.NoAction);

        builder
            .HasOne(x => x.Webhook)
            .WithMany(w => w.Deliveries)
            .HasForeignKey(x => x.WebhookId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
