using AiChatbot.Domain.Modules.Identity.Entities;
using AiChatbot.Domain.Modules.Knowledge.Entities;
using AiChatbot.Domain.Modules.Models.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AiChatbot.Persistence.Configurations;

public sealed class KnowledgeBaseConfiguration : IEntityTypeConfiguration<KnowledgeBase>
{
    public void Configure(EntityTypeBuilder<KnowledgeBase> builder)
    {
        builder.ToTable("knowledge_bases");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Name).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Description).HasColumnType("longtext");
        builder.Property(x => x.Visibility).HasMaxLength(50);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(50);
        builder.HasIndex(x => x.OwnerUserId);
        builder.HasIndex(x => new { x.OwnerUserId, x.Status });

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.OwnerUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<AiModel>()
            .WithMany()
            .HasForeignKey(x => x.EmbeddingModelId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}

public sealed class KnowledgeDocumentConfiguration : IEntityTypeConfiguration<KnowledgeDocument>
{
    public void Configure(EntityTypeBuilder<KnowledgeDocument> builder)
    {
        builder.ToTable("knowledge_documents");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Title).HasMaxLength(300);
        builder.Property(x => x.OriginalFileName).HasMaxLength(500);
        builder.Property(x => x.ContentType).HasMaxLength(200);
        builder.Property(x => x.FileExtension).HasMaxLength(50);
        builder.Property(x => x.FileHash).HasMaxLength(128);
        builder.Property(x => x.BinaryData).HasColumnType("longblob").IsRequired();
        builder.Property(x => x.ExtractedText).HasColumnType("longtext");
        builder.Property(x => x.ProcessingStatus).HasConversion<string>().HasMaxLength(50);
        builder.Property(x => x.ProcessingError).HasColumnType("longtext");
        builder.HasIndex(x => x.KnowledgeBaseId);
        builder.HasIndex(x => x.ProcessingStatus);
        builder.HasIndex(x => x.FileHash);

        builder.HasOne(x => x.KnowledgeBase)
            .WithMany(x => x.Documents)
            .HasForeignKey(x => x.KnowledgeBaseId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.UploadedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class DocumentChunkConfiguration : IEntityTypeConfiguration<DocumentChunk>
{
    public void Configure(EntityTypeBuilder<DocumentChunk> builder)
    {
        builder.ToTable("document_chunks");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Content).HasColumnType("longtext");
        builder.Property(x => x.MetadataJson).HasColumnType("json");
        builder.HasIndex(x => new { x.KnowledgeDocumentId, x.ChunkIndex }).IsUnique();

        builder.HasOne(x => x.KnowledgeDocument)
            .WithMany(x => x.Chunks)
            .HasForeignKey(x => x.KnowledgeDocumentId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class EmbeddingConfiguration : IEntityTypeConfiguration<Embedding>
{
    public void Configure(EntityTypeBuilder<Embedding> builder)
    {
        builder.ToTable("embeddings");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.VectorJson).HasColumnType("longtext");
        builder.Property(x => x.VectorBinary).HasColumnType("longblob");
        builder.HasIndex(x => x.DocumentChunkId).IsUnique();

        builder.HasOne(x => x.DocumentChunk)
            .WithOne(x => x.Embedding)
            .HasForeignKey<Embedding>(x => x.DocumentChunkId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<AiModel>()
            .WithMany()
            .HasForeignKey(x => x.EmbeddingModelId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
