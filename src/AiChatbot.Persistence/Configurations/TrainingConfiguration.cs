using AiChatbot.Domain.Modules.Identity.Entities;
using AiChatbot.Domain.Modules.Models.Entities;
using AiChatbot.Domain.Modules.Training.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AiChatbot.Persistence.Configurations;

public sealed class TrainingDatasetConfiguration : IEntityTypeConfiguration<TrainingDataset>
{
    public void Configure(EntityTypeBuilder<TrainingDataset> builder)
    {
        builder.ToTable("training_datasets");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Name).HasMaxLength(200);
        builder.Property(x => x.Description).HasColumnType("longtext");
        builder.Property(x => x.DatasetType).HasMaxLength(100);
        builder.Property(x => x.Format).HasConversion<string>().HasMaxLength(30);
        builder.Property(x => x.OriginalFileName).HasMaxLength(500);
        builder.Property(x => x.ContentType).HasMaxLength(200);
        builder.Property(x => x.FileHash).HasMaxLength(128);
        builder.Property(x => x.BinaryData).HasColumnType("longblob").IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(50);
        builder.HasIndex(x => x.UploadedByUserId);
        builder.HasIndex(x => x.Status);
        builder.HasIndex(x => x.FileHash);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.UploadedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class TrainingExampleConfiguration : IEntityTypeConfiguration<TrainingExample>
{
    public void Configure(EntityTypeBuilder<TrainingExample> builder)
    {
        builder.ToTable("training_examples");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Instruction).HasColumnType("longtext");
        builder.Property(x => x.Input).HasColumnType("longtext");
        builder.Property(x => x.ExpectedOutput).HasColumnType("longtext");
        builder.Property(x => x.MetadataJson).HasColumnType("json");
        builder.Property(x => x.ValidationErrors).HasColumnType("longtext");
        builder.Property(x => x.ValidationStatus).HasMaxLength(50);
        builder.HasIndex(x => x.TrainingDatasetId);

        builder.HasOne(x => x.TrainingDataset)
            .WithMany(x => x.Examples)
            .HasForeignKey(x => x.TrainingDatasetId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class TrainingJobConfiguration : IEntityTypeConfiguration<TrainingJob>
{
    public void Configure(EntityTypeBuilder<TrainingJob> builder)
    {
        builder.ToTable("training_jobs");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(50);
        builder.Property(x => x.ProgressPercentage).HasPrecision(5, 2);
        builder.Property(x => x.CurrentStep).HasMaxLength(500);
        builder.Property(x => x.FailureReason).HasColumnType("longtext");
        builder.Property(x => x.ConfigurationJson).HasColumnType("json");
        builder.Property(x => x.MetricsJson).HasColumnType("json");
        builder.HasIndex(x => x.Status);
        builder.HasIndex(x => x.ModelId);
        builder.HasIndex(x => x.TrainingDatasetId);

        builder.HasOne(x => x.TrainingDataset)
            .WithMany()
            .HasForeignKey(x => x.TrainingDatasetId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<AiModel>()
            .WithMany()
            .HasForeignKey(x => x.ModelId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<ModelVersion>()
            .WithMany()
            .HasForeignKey(x => x.ModelVersionId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.RequestedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class TrainingMetricConfiguration : IEntityTypeConfiguration<TrainingMetric>
{
    public void Configure(EntityTypeBuilder<TrainingMetric> builder)
    {
        builder.ToTable("training_metrics");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Name).HasMaxLength(100);
        builder.Property(x => x.Value).HasPrecision(18, 8);
        builder.HasIndex(x => new { x.TrainingJobId, x.Step, x.Name });

        builder.HasOne(x => x.TrainingJob)
            .WithMany(x => x.Metrics)
            .HasForeignKey(x => x.TrainingJobId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
