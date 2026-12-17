using App.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace App.Data.Configurations;

public sealed class BoardWebhookConfiguration : IEntityTypeConfiguration<BoardWebhook>
{
    public void Configure(EntityTypeBuilder<BoardWebhook> builder)
    {
        builder.ToTable("BoardWebhooks");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.Name).IsRequired().HasMaxLength(120);
        builder.Property(x => x.Url).IsRequired().HasMaxLength(2048);
        builder.Property(x => x.Secret).HasMaxLength(256);
        builder.Property(x => x.EventsJson).IsRequired().HasMaxLength(2000);
        builder.Property(x => x.LastError).HasMaxLength(500);
        builder.Property(x => x.CreatedBy).IsRequired().HasMaxLength(256);
        builder.Property(x => x.ModifiedBy).IsRequired().HasMaxLength(256);

        builder.HasIndex(x => new { x.BoardId, x.IsEnabled });

        builder
            .HasOne(x => x.Board)
            .WithMany(b => b.Webhooks)
            .HasForeignKey(x => x.BoardId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
