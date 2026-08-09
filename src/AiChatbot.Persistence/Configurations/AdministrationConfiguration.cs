using AiChatbot.Domain.Modules.Administration.Entities;
using AiChatbot.Domain.Modules.Conversations.Entities;
using AiChatbot.Domain.Modules.Identity.Entities;
using AiChatbot.Domain.Modules.Models.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AiChatbot.Persistence.Configurations;

public sealed class FeatureFlagConfiguration : IEntityTypeConfiguration<FeatureFlag>
{
    public void Configure(EntityTypeBuilder<FeatureFlag> builder)
    {
        builder.ToTable("feature_flags");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Key).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(1000);
        builder.Property(x => x.ConfigurationJson).HasColumnType("json");
        builder.HasIndex(x => x.Key).IsUnique();
        builder.HasIndex(x => x.IsEnabled);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.UpdatedByUserId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}

public sealed class SystemSettingConfiguration : IEntityTypeConfiguration<SystemSetting>
{
    public void Configure(EntityTypeBuilder<SystemSetting> builder)
    {
        builder.ToTable("system_settings");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Key).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Group).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Value).HasColumnType("longtext");
        builder.Property(x => x.ValueType).HasMaxLength(50).IsRequired();
        builder.HasIndex(x => x.Key).IsUnique();
        builder.HasIndex(x => x.Group);
        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}

public sealed class UserFeedbackConfiguration : IEntityTypeConfiguration<UserFeedback>
{
    public void Configure(EntityTypeBuilder<UserFeedback> builder)
    {
        builder.ToTable("user_feedback");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Type).HasConversion<string>().HasMaxLength(50);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(50);
        builder.Property(x => x.Comment).HasColumnType("longtext");
        builder.Property(x => x.AdministratorNote).HasColumnType("longtext");
        builder.HasIndex(x => x.UserId);
        builder.HasIndex(x => x.MessageId);
        builder.HasIndex(x => x.Status);
        builder.HasIndex(x => x.CreatedAtUtc);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Conversation>()
            .WithMany()
            .HasForeignKey(x => x.ConversationId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne<Message>()
            .WithMany()
            .HasForeignKey(x => x.MessageId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.ReviewedByUserId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}

public sealed class UsageLogConfiguration : IEntityTypeConfiguration<UsageLog>
{
    public void Configure(EntityTypeBuilder<UsageLog> builder)
    {
        builder.ToTable("usage_logs");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Provider).HasMaxLength(100);
        builder.Property(x => x.Operation).HasMaxLength(100);
        builder.Property(x => x.ErrorCode).HasMaxLength(100);
        builder.HasIndex(x => x.UserId);
        builder.HasIndex(x => x.ModelId);
        builder.HasIndex(x => x.OccurredAtUtc);
        builder.HasIndex(x => new { x.Provider, x.OccurredAtUtc });
        builder.HasIndex(x => new { x.Succeeded, x.OccurredAtUtc });

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne<Conversation>()
            .WithMany()
            .HasForeignKey(x => x.ConversationId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne<Message>()
            .WithMany()
            .HasForeignKey(x => x.MessageId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne<AiModel>()
            .WithMany()
            .HasForeignKey(x => x.ModelId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

public sealed class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.ToTable("audit_logs");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Action).HasMaxLength(150);
        builder.Property(x => x.EntityName).HasMaxLength(150);
        builder.Property(x => x.EntityId).HasMaxLength(100);
        builder.Property(x => x.OldValuesJson).HasColumnType("longtext");
        builder.Property(x => x.NewValuesJson).HasColumnType("longtext");
        builder.Property(x => x.IpAddress).HasMaxLength(64);
        builder.Property(x => x.UserAgent).HasMaxLength(1000);
        builder.Property(x => x.CorrelationId).HasMaxLength(200);
        builder.HasIndex(x => x.CreatedAtUtc);
        builder.HasIndex(x => x.UserId);
        builder.HasIndex(x => new { x.EntityName, x.EntityId });
        builder.HasIndex(x => x.CorrelationId);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

public sealed class SystemLogConfiguration : IEntityTypeConfiguration<SystemLog>
{
    public void Configure(EntityTypeBuilder<SystemLog> builder)
    {
        builder.ToTable("system_logs");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Level).HasConversion<string>().HasMaxLength(30);
        builder.Property(x => x.Category).HasMaxLength(250);
        builder.Property(x => x.Message).HasColumnType("longtext");
        builder.Property(x => x.Exception).HasColumnType("longtext");
        builder.Property(x => x.PropertiesJson).HasColumnType("longtext");
        builder.Property(x => x.TraceId).HasMaxLength(200);
        builder.Property(x => x.RequestPath).HasMaxLength(2000);
        builder.Property(x => x.RequestMethod).HasMaxLength(20);
        builder.HasIndex(x => x.OccurredAtUtc);
        builder.HasIndex(x => x.Level);
        builder.HasIndex(x => x.TraceId);
        builder.HasIndex(x => new { x.Level, x.OccurredAtUtc });
    }
}

public sealed class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.ToTable("notifications");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Title).HasMaxLength(300);
        builder.Property(x => x.Message).HasColumnType("longtext");
        builder.Property(x => x.Type).HasMaxLength(100);
        builder.Property(x => x.ActionUrl).HasMaxLength(2000);
        builder.HasIndex(x => new { x.UserId, x.IsRead, x.CreatedAtUtc });

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
