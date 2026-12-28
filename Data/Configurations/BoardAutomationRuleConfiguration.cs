using App.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace App.Data.Configurations;

public sealed class BoardAutomationRuleConfiguration : IEntityTypeConfiguration<BoardAutomationRule>
{
    public void Configure(EntityTypeBuilder<BoardAutomationRule> builder)
    {
        builder.ToTable("BoardAutomationRules");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.Name).IsRequired().HasMaxLength(120);
        builder.Property(x => x.ActionMessage).HasMaxLength(500);
        builder.Property(x => x.ConditionsJson).HasMaxLength(8000);
        builder.Property(x => x.ActionsJson).HasMaxLength(8000);
        builder.Property(x => x.CreatedBy).IsRequired().HasMaxLength(256);
        builder.Property(x => x.ModifiedBy).IsRequired().HasMaxLength(256);

        builder.HasIndex(x => new
        {
            x.BoardId,
            x.IsEnabled,
            x.TriggerType,
        });

        builder
            .HasOne(x => x.Board)
            .WithMany(b => b.AutomationRules)
            .HasForeignKey(x => x.BoardId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
