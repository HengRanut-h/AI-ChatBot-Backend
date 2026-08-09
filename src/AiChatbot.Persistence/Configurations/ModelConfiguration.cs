using AiChatbot.Domain.Modules.Identity.Entities;
using AiChatbot.Domain.Modules.Models.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AiChatbot.Persistence.Configurations;

public sealed class AiModelConfiguration : IEntityTypeConfiguration<AiModel>
{
    public void Configure(EntityTypeBuilder<AiModel> builder)
    {
        builder.ToTable("ai_models");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Name).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Slug).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Provider).HasConversion<string>().HasMaxLength(50);
        builder.Property(x => x.ModelType).HasMaxLength(50);
        builder.Property(x => x.Description).HasColumnType("longtext");
        builder.Property(x => x.Version).HasMaxLength(100);
        builder.Property(x => x.DefaultTemperature).HasPrecision(5, 3);
        builder.Property(x => x.MinimumTemperature).HasPrecision(5, 3);
        builder.Property(x => x.MaximumTemperature).HasPrecision(5, 3);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(50);
        builder.HasIndex(x => x.Slug).IsUnique();
        builder.HasIndex(x => x.IsActive);
        builder.HasIndex(x => new { x.IsDefault, x.IsActive });

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.CreatedByUserId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}

public sealed class ModelVersionConfiguration : IEntityTypeConfiguration<ModelVersion>
{
    public void Configure(EntityTypeBuilder<ModelVersion> builder)
    {
        builder.ToTable("model_versions");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.VersionName).HasMaxLength(150);
        builder.Property(x => x.Description).HasColumnType("longtext");
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(50);
        builder.Property(x => x.FileHash).HasMaxLength(128);
        builder.Property(x => x.Format).HasMaxLength(50);
        builder.Property(x => x.Quantization).HasMaxLength(100);
        builder.HasIndex(x => new { x.ModelId, x.VersionNumber }).IsUnique();

        builder.HasOne(x => x.Model)
            .WithMany(x => x.Versions)
            .HasForeignKey(x => x.ModelId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.CreatedByUserId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

public sealed class ModelConfigurationConfiguration : IEntityTypeConfiguration<ModelConfiguration>
{
    public void Configure(EntityTypeBuilder<ModelConfiguration> builder)
    {
        builder.ToTable("model_configurations");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Name).HasMaxLength(150);
        builder.Property(x => x.Temperature).HasPrecision(5, 3);
        builder.Property(x => x.TopP).HasPrecision(5, 3);
        builder.Property(x => x.FrequencyPenalty).HasPrecision(5, 3);
        builder.Property(x => x.PresencePenalty).HasPrecision(5, 3);
        builder.Property(x => x.StopSequencesJson).HasColumnType("json");
        builder.Property(x => x.SystemPrompt).HasColumnType("longtext");
        builder.HasIndex(x => new { x.ModelId, x.IsDefault });

        builder.HasOne(x => x.Model)
            .WithMany(x => x.Configurations)
            .HasForeignKey(x => x.ModelId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}

public sealed class ModelArtifactConfiguration : IEntityTypeConfiguration<ModelArtifact>
{
    public void Configure(EntityTypeBuilder<ModelArtifact> builder)
    {
        builder.ToTable("model_artifacts");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.FileName).HasMaxLength(500);
        builder.Property(x => x.ContentType).HasMaxLength(200);
        builder.Property(x => x.FileExtension).HasMaxLength(50);
        builder.Property(x => x.FileHash).HasMaxLength(128);
        builder.Property(x => x.UploadStatus).HasConversion<string>().HasMaxLength(50);
        builder.HasIndex(x => x.ModelVersionId);
        builder.HasIndex(x => x.FileHash);

        builder.HasOne(x => x.ModelVersion)
            .WithMany(x => x.Artifacts)
            .HasForeignKey(x => x.ModelVersionId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class ModelArtifactChunkConfiguration : IEntityTypeConfiguration<ModelArtifactChunk>
{
    public void Configure(EntityTypeBuilder<ModelArtifactChunk> builder)
    {
        builder.ToTable("model_artifact_chunks");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.ChunkHash).HasMaxLength(128);
        builder.Property(x => x.BinaryData).HasColumnType("longblob").IsRequired();
        builder.HasIndex(x => new { x.ModelArtifactId, x.ChunkIndex }).IsUnique();

        builder.HasOne(x => x.ModelArtifact)
            .WithMany(x => x.Chunks)
            .HasForeignKey(x => x.ModelArtifactId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class SystemPromptConfiguration : IEntityTypeConfiguration<SystemPrompt>
{
    public void Configure(EntityTypeBuilder<SystemPrompt> builder)
    {
        builder.ToTable("system_prompts");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Name).HasMaxLength(200);
        builder.Property(x => x.Description).HasMaxLength(1000);
        builder.Property(x => x.Content).HasColumnType("longtext");
        builder.Property(x => x.Category).HasMaxLength(100);
        builder.HasIndex(x => new { x.IsDefault, x.IsActive });

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.CreatedByUserId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}
