using App.Core.Boards;
using App.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace App.Data.Configurations;

public sealed class CardConfiguration : IEntityTypeConfiguration<Card>
{
    public void Configure(EntityTypeBuilder<Card> builder)
    {
        builder.ToTable("Cards");

        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();

        builder.Property(c => c.CardKey).IsRequired().HasMaxLength(24);
        builder.Property(c => c.Title).IsRequired().HasMaxLength(300);
        builder.Property(c => c.DescriptionMarkdown).HasMaxLength(20000);
        builder.Property(c => c.Position).IsRequired().HasMaxLength(128);
        builder.Property(c => c.StoryPoints).HasPrecision(6, 2);
        builder.Property(c => c.EstimatedMinutes);
        builder.Property(c => c.CoverColor).HasMaxLength(32);
        builder.Property(c => c.Resolution).HasMaxLength(80);
        builder.Property(c => c.IsFlagged).HasDefaultValue(false);
        builder.Property(c => c.FlagNote).HasMaxLength(1000);
        builder.Property(c => c.RecurrenceIntervalDays).HasDefaultValue(7);
        builder.Property(c => c.RecurrenceMode).HasDefaultValue(CardRecurrenceMode.AfterCompletion);
        builder.Property(c => c.RecurrenceRequeueImmediately).HasDefaultValue(false);
        builder
            .Property(c => c.RecurrenceIntervalUnit)
            .HasDefaultValue(RecurrenceIntervalUnit.Days);
        builder.Property(c => c.RecurrenceIntervalValue).HasDefaultValue(1);
        builder.Property(c => c.RecurrenceDaysOfWeek).HasDefaultValue(0);
        builder
            .Property(c => c.RecurrenceMonthlyPattern)
            .HasDefaultValue(RecurrenceMonthlyPattern.DayOfMonth);
        builder.Property(c => c.RecurrenceResetChecklists).HasDefaultValue(true);
        builder.Property(c => c.CreatedBy).IsRequired().HasMaxLength(256);
        builder.Property(c => c.ModifiedBy).IsRequired().HasMaxLength(256);

        builder.HasIndex(c => new { c.BoardId, c.CardKey }).IsUnique();
        builder.HasIndex(c => new { c.BoardId, c.CardNumber }).IsUnique();
        builder.HasIndex(c => new
        {
            c.BoardId,
            c.ColumnId,
            c.SwimlaneId,
            c.Position,
        });
        builder.HasIndex(c => c.DueDate);
        builder.HasIndex(c => c.WorkItemTypeId);
        builder.HasIndex(c => c.ParentCardId);
        builder.HasIndex(c => c.NextRequeueAt);

        builder
            .HasOne(c => c.Board)
            .WithMany(b => b.Cards)
            .HasForeignKey(c => c.BoardId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasOne(c => c.Column)
            .WithMany(col => col.Cards)
            .HasForeignKey(c => c.ColumnId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne(c => c.Swimlane)
            .WithMany(s => s.Cards)
            .HasForeignKey(c => c.SwimlaneId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne(c => c.WorkItemType)
            .WithMany(t => t.Cards)
            .HasForeignKey(c => c.WorkItemTypeId)
            .OnDelete(DeleteBehavior.NoAction);

        builder
            .HasOne(c => c.ParentCard)
            .WithMany(p => p.ChildCards)
            .HasForeignKey(c => c.ParentCardId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
