using App.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace App.Data.Configurations;

public sealed class BoardAutomationExecutionConfiguration
    : IEntityTypeConfiguration<BoardAutomationExecution>
{
    public void Configure(EntityTypeBuilder<BoardAutomationExecution> builder)
    {
        builder.ToTable("BoardAutomationExecutions");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.TriggerType).IsRequired().HasMaxLength(64);
        builder.Property(x => x.Summary).IsRequired().HasMaxLength(500);
        builder.Property(x => x.ErrorMessage).HasMaxLength(1000);

        builder.HasIndex(x => new { x.BoardId, x.ExecutedAt });
        builder.HasIndex(x => new { x.RuleId, x.ExecutedAt });

        builder
            .HasOne(x => x.Board)
            .WithMany()
            .HasForeignKey(x => x.BoardId)
            .OnDelete(DeleteBehavior.NoAction);

        builder
            .HasOne(x => x.Rule)
            .WithMany(r => r.Executions)
            .HasForeignKey(x => x.RuleId)
            .OnDelete(DeleteBehavior.Cascade);

        builder
            .HasOne(x => x.Card)
            .WithMany()
            .HasForeignKey(x => x.CardId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
