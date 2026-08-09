using AiChatbot.Domain.Modules.Administration.Entities;
using AiChatbot.Domain.Modules.Conversations.Entities;
using AiChatbot.Domain.Modules.Identity.Entities;
using AiChatbot.Domain.Modules.Knowledge.Entities;
using AiChatbot.Domain.Modules.Models.Entities;
using AiChatbot.Domain.Modules.Training.Entities;
using Microsoft.EntityFrameworkCore;

namespace AiChatbot.Persistence;

public sealed class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<Permission> Permissions => Set<Permission>();
    public DbSet<UserRole> UserRoles => Set<UserRole>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<UserActionToken> UserActionTokens => Set<UserActionToken>();

    public DbSet<Conversation> Conversations => Set<Conversation>();
    public DbSet<Message> Messages => Set<Message>();
    public DbSet<MessageAttachment> MessageAttachments => Set<MessageAttachment>();

    public DbSet<AiModel> AiModels => Set<AiModel>();
    public DbSet<ModelVersion> ModelVersions => Set<ModelVersion>();
    public DbSet<ModelConfiguration> ModelConfigurations => Set<ModelConfiguration>();
    public DbSet<ModelArtifact> ModelArtifacts => Set<ModelArtifact>();
    public DbSet<ModelArtifactChunk> ModelArtifactChunks => Set<ModelArtifactChunk>();
    public DbSet<SystemPrompt> SystemPrompts => Set<SystemPrompt>();

    public DbSet<KnowledgeBase> KnowledgeBases => Set<KnowledgeBase>();
    public DbSet<KnowledgeDocument> KnowledgeDocuments => Set<KnowledgeDocument>();
    public DbSet<DocumentChunk> DocumentChunks => Set<DocumentChunk>();
    public DbSet<Embedding> Embeddings => Set<Embedding>();

    public DbSet<TrainingDataset> TrainingDatasets => Set<TrainingDataset>();
    public DbSet<TrainingExample> TrainingExamples => Set<TrainingExample>();
    public DbSet<TrainingJob> TrainingJobs => Set<TrainingJob>();
    public DbSet<TrainingMetric> TrainingMetrics => Set<TrainingMetric>();

    public DbSet<FeatureFlag> FeatureFlags => Set<FeatureFlag>();
    public DbSet<SystemSetting> SystemSettings => Set<SystemSetting>();
    public DbSet<UserFeedback> UserFeedback => Set<UserFeedback>();
    public DbSet<UsageLog> UsageLogs => Set<UsageLog>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<SystemLog> SystemLogs => Set<SystemLog>();
    public DbSet<Notification> Notifications => Set<Notification>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly);
    }
}
