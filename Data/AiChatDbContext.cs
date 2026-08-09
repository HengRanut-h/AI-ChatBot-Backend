using AiChatbot.Api.Entities;
using Microsoft.EntityFrameworkCore;
using AiChatbot.Api.Entities.Artifacts;
namespace AiChatbot.Api.Data;

public sealed class AiChatDbContext(
    DbContextOptions<AiChatDbContext> options
) : DbContext(options)
{
    public DbSet<Conversation> Conversations =>
        Set<Conversation>();

    public DbSet<ChatMessage> ChatMessages =>
        Set<ChatMessage>();

    protected override void OnModelCreating(
        ModelBuilder modelBuilder
    )
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.HasCharSet("utf8mb4");

        ConfigureConversation(modelBuilder);
        ConfigureChatMessage(modelBuilder);
    }

    private static void ConfigureConversation(
        ModelBuilder modelBuilder
    )
    {
        var entity = modelBuilder.Entity<Conversation>();

        entity.ToTable("conversations");

        entity.HasKey(conversation => conversation.Id);

        entity.Property(conversation => conversation.Title)
            .HasMaxLength(200)
            .IsRequired();

        entity.Property(conversation => conversation.CreatedAtUtc)
            .IsRequired();

        entity.Property(conversation => conversation.UpdatedAtUtc)
            .IsRequired();

        entity.HasMany(conversation => conversation.Messages)
            .WithOne(message => message.Conversation)
            .HasForeignKey(message => message.ConversationId)
            .OnDelete(DeleteBehavior.Cascade);
    }

    private static void ConfigureChatMessage(
        ModelBuilder modelBuilder
    )
    {
        var entity = modelBuilder.Entity<ChatMessage>();

        entity.ToTable("chat_messages");

        entity.HasKey(message => message.Id);

        entity.Property(message => message.Role)
            .HasMaxLength(20)
            .IsRequired();

        entity.Property(message => message.Content)
            .HasColumnType("longtext")
            .IsRequired();

        entity.Property(message => message.CreatedAtUtc)
            .IsRequired();

        entity.HasIndex(message => message.ConversationId);

        entity.HasIndex(message => message.CreatedAtUtc);
    }
    
    // ai
    
    public DbSet<ModelArtifact> ModelArtifacts =>
        Set<ModelArtifact>();

    public DbSet<ModelArtifactChunk> ModelArtifactChunks =>
        Set<ModelArtifactChunk>();
    
    private static void ConfigureModelArtifact(
        ModelBuilder modelBuilder
    )
    {
        var entity = modelBuilder.Entity<ModelArtifact>();

        entity.ToTable("model_artifacts");

        entity.HasKey(artifact => artifact.Id);

        entity.Property(artifact => artifact.Name)
            .HasMaxLength(200)
            .IsRequired();

        entity.Property(artifact => artifact.ArtifactType)
            .HasMaxLength(50)
            .IsRequired();

        entity.Property(artifact => artifact.OriginalFileName)
            .HasMaxLength(255)
            .IsRequired();

        entity.Property(artifact => artifact.ContentType)
            .HasMaxLength(150)
            .IsRequired();

        entity.Property(artifact => artifact.Sha256)
            .HasMaxLength(64)
            .IsRequired();

        entity.HasIndex(artifact => artifact.Name);

        entity.HasIndex(artifact => artifact.IsActive);

        entity.HasMany(artifact => artifact.Chunks)
            .WithOne(chunk => chunk.Artifact)
            .HasForeignKey(chunk => chunk.ArtifactId)
            .OnDelete(DeleteBehavior.Cascade);
    }

    private static void ConfigureModelArtifactChunk(
        ModelBuilder modelBuilder
    )
    {
        var entity = modelBuilder.Entity<ModelArtifactChunk>();

        entity.ToTable("model_artifact_chunks");

        entity.HasKey(chunk => chunk.Id);

        entity.Property(chunk => chunk.Id)
            .ValueGeneratedOnAdd();

        entity.Property(chunk => chunk.Data)
            .HasColumnType("mediumblob")
            .IsRequired();

        entity.HasIndex(chunk => new
            {
                chunk.ArtifactId,
                chunk.ChunkIndex
            })
            .IsUnique();
    }
}