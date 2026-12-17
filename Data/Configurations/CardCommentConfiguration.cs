using App.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace App.Data.Configurations;

public sealed class CardCommentConfiguration : IEntityTypeConfiguration<CardComment>
{
    public void Configure(EntityTypeBuilder<CardComment> builder)
    {
        builder.ToTable("CardComments");

        builder.HasKey(cm => cm.Id);
        builder.Property(cm => cm.Id).ValueGeneratedNever();

        builder.Property(cm => cm.BodyMarkdown).IsRequired().HasMaxLength(10000);
        builder.Property(cm => cm.CreatedBy).IsRequired().HasMaxLength(256);
        builder.Property(cm => cm.ModifiedBy).IsRequired().HasMaxLength(256);

        builder.HasIndex(cm => new { cm.CardId, cm.CreatedAt });

        builder
            .HasOne(cm => cm.Card)
            .WithMany(c => c.Comments)
            .HasForeignKey(cm => cm.CardId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasOne(cm => cm.Author)
            .WithMany()
            .HasForeignKey(cm => cm.AuthorId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
