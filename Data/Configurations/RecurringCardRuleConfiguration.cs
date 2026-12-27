using App.Core.Boards;
using App.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace App.Data.Configurations;

public sealed class RecurringCardRuleConfiguration : IEntityTypeConfiguration<RecurringCardRule>
{
    public void Configure(EntityTypeBuilder<RecurringCardRule> builder)
    {
        builder.ToTable("RecurringCardRules");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.Name).IsRequired().HasMaxLength(120);
        builder.Property(x => x.TitlePattern).IsRequired().HasMaxLength(300);
        builder.Property(x => x.DescriptionMarkdown).HasMaxLength(20000);
        builder.Property(x => x.IntervalUnit).HasDefaultValue(RecurrenceIntervalUnit.Days);
        builder.Property(x => x.IntervalValue).HasDefaultValue(1);
        builder.Property(x => x.DaysOfWeek).HasDefaultValue(0);
        builder
            .Property(x => x.MonthlyPattern)
            .HasDefaultValue(RecurrenceMonthlyPattern.DayOfMonth);
        builder.Property(x => x.CreatedBy).IsRequired().HasMaxLength(256);
        builder.Property(x => x.ModifiedBy).IsRequired().HasMaxLength(256);

        builder.HasIndex(x => new { x.BoardId, x.IsEnabled });
        builder.HasIndex(x => new
        {
            x.IsEnabled,
            x.Frequency,
            x.NextRunAt,
        });

        builder
            .HasOne(x => x.Board)
            .WithMany(b => b.RecurringCardRules)
            .HasForeignKey(x => x.BoardId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasOne(x => x.TargetColumn)
            .WithMany()
            .HasForeignKey(x => x.TargetColumnId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne(x => x.TargetSwimlane)
            .WithMany()
            .HasForeignKey(x => x.TargetSwimlaneId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne(x => x.CardTemplate)
            .WithMany()
            .HasForeignKey(x => x.CardTemplateId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne(x => x.SourceCard)
            .WithMany()
            .HasForeignKey(x => x.SourceCardId)
            .OnDelete(DeleteBehavior.Restrict);

        builder
            .HasOne(x => x.CreatedByUser)
            .WithMany()
            .HasForeignKey(x => x.CreatedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
