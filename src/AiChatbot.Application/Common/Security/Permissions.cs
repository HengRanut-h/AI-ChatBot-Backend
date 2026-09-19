namespace AiChatbot.Application.Common.Security;

public static class Permissions
{
    // =========================================================
    // USERS
    // =========================================================

    public const string UsersView =
        "users.view";

    public const string UsersManage =
        "users.manage";

    public const string UsersCreate =
        "users.create";

    public const string UsersUpdate =
        "users.update";

    public const string UsersDelete =
        "users.delete";


    // =========================================================
    // ROLES
    // =========================================================

    public const string RolesView =
        "roles.view";

    public const string RolesManage =
        "roles.manage";

    public const string RolesCreate =
        "roles.create";

    public const string RolesUpdate =
        "roles.update";

    public const string RolesDelete =
        "roles.delete";

    public const string RolesAssign =
        "roles.assign";


    // =========================================================
    // PERMISSIONS
    // =========================================================

    public const string PermissionsView =
        "permissions.view";

    public const string PermissionsManage =
        "permissions.manage";

    public const string PermissionsAssign =
        "permissions.assign";


    // =========================================================
    // AI MODELS
    // =========================================================

    public const string ModelsView =
        "models.view";

    public const string ModelsManage =
        "models.manage";

    public const string ModelsCreate =
        "models.create";

    public const string ModelsUpdate =
        "models.update";

    public const string ModelsDelete =
        "models.delete";

    public const string ModelsUpload =
        "models.upload";

    public const string ModelsConfigure =
        "models.configure";

    public const string ModelsActivate =
        "models.activate";

    public const string ModelsSetDefault =
        "models.set-default";


    // =========================================================
    // MODEL VERSIONS
    // =========================================================

    public const string ModelVersionsView =
        "modelversions.view";

    public const string ModelVersionsManage =
        "modelversions.manage";

    public const string ModelVersionsCreate =
        "modelversions.create";

    public const string ModelVersionsDelete =
        "modelversions.delete";


    // =========================================================
    // KNOWLEDGE BASES
    // =========================================================

    public const string KnowledgeView =
        "knowledge.view";

    public const string KnowledgeManage =
        "knowledge.manage";

    public const string KnowledgeCreate =
        "knowledge.create";

    public const string KnowledgeUpdate =
        "knowledge.update";

    public const string KnowledgeDelete =
        "knowledge.delete";


    // =========================================================
    // DOCUMENTS
    // =========================================================

    public const string DocumentsView =
        "documents.view";

    public const string DocumentsManage =
        "documents.manage";

    public const string DocumentsUpload =
        "documents.upload";

    public const string DocumentsDelete =
        "documents.delete";

    public const string DocumentsReprocess =
        "documents.reprocess";


    // =========================================================
    // TRAINING
    // =========================================================

    public const string TrainingView =
        "training.view";

    public const string TrainingManage =
        "training.manage";

    public const string TrainingStart =
        "training.start";

    public const string TrainingCancel =
        "training.cancel";

    public const string TrainingDelete =
        "training.delete";


    // =========================================================
    // CONVERSATIONS
    // =========================================================

    public const string ConversationsView =
        "conversations.view";

    public const string ConversationsManage =
        "conversations.manage";

    public const string ConversationsDelete =
        "conversations.delete";

    public const string ConversationsShare =
        "conversations.share";


    // =========================================================
    // SYSTEM PROMPTS
    // =========================================================

    public const string PromptsView =
        "prompts.view";

    public const string PromptsManage =
        "prompts.manage";

    public const string PromptsCreate =
        "prompts.create";

    public const string PromptsUpdate =
        "prompts.update";

    public const string PromptsDelete =
        "prompts.delete";

    public const string PromptsSetDefault =
        "prompts.set-default";


    // =========================================================
    // FEEDBACK
    // =========================================================

    public const string FeedbackView =
        "feedback.view";

    public const string FeedbackManage =
        "feedback.manage";

    public const string FeedbackReview =
        "feedback.review";

    public const string FeedbackDelete =
        "feedback.delete";


    // =========================================================
    // NOTIFICATIONS
    // =========================================================

    public const string NotificationsView =
        "notifications.view";

    public const string NotificationsManage =
        "notifications.manage";

    public const string NotificationsSend =
        "notifications.send";


    // =========================================================
    // USAGE
    // =========================================================

    public const string UsageView =
        "usage.view";

    public const string UsageManage =
        "usage.manage";

    public const string UsageExport =
        "usage.export";


    // =========================================================
    // AUDIT
    // =========================================================

    public const string AuditView =
        "audit.view";

    public const string AuditExport =
        "audit.export";


    // =========================================================
    // SYSTEM LOGS
    // =========================================================

    public const string SystemLogsView =
        "systemlogs.view";

    public const string SystemLogsManage =
        "systemlogs.manage";

    public const string SystemLogsDelete =
        "systemlogs.delete";


    // =========================================================
    // SETTINGS
    // =========================================================

    public const string SettingsView =
        "settings.view";

    public const string SettingsManage =
        "settings.manage";


    // =========================================================
    // FEATURE FLAGS
    // =========================================================

    public const string FeatureFlagsView =
        "featureflags.view";

    public const string FeatureFlagsManage =
        "featureflags.manage";


    // =========================================================
    // ADMIN DASHBOARD
    // =========================================================

    public const string DashboardView =
        "dashboard.view";


    // =========================================================
    // ALL PERMISSIONS
    // =========================================================

    public static readonly string[] All =
    [
        // Users
        UsersView,
        UsersManage,
        UsersCreate,
        UsersUpdate,
        UsersDelete,

        // Roles
        RolesView,
        RolesManage,
        RolesCreate,
        RolesUpdate,
        RolesDelete,
        RolesAssign,

        // Permissions
        PermissionsView,
        PermissionsManage,
        PermissionsAssign,

        // Models
        ModelsView,
        ModelsManage,
        ModelsCreate,
        ModelsUpdate,
        ModelsDelete,
        ModelsUpload,
        ModelsConfigure,
        ModelsActivate,
        ModelsSetDefault,

        // Model versions
        ModelVersionsView,
        ModelVersionsManage,
        ModelVersionsCreate,
        ModelVersionsDelete,

        // Knowledge
        KnowledgeView,
        KnowledgeManage,
        KnowledgeCreate,
        KnowledgeUpdate,
        KnowledgeDelete,

        // Documents
        DocumentsView,
        DocumentsManage,
        DocumentsUpload,
        DocumentsDelete,
        DocumentsReprocess,

        // Training
        TrainingView,
        TrainingManage,
        TrainingStart,
        TrainingCancel,
        TrainingDelete,

        // Conversations
        ConversationsView,
        ConversationsManage,
        ConversationsDelete,
        ConversationsShare,

        // Prompts
        PromptsView,
        PromptsManage,
        PromptsCreate,
        PromptsUpdate,
        PromptsDelete,
        PromptsSetDefault,

        // Feedback
        FeedbackView,
        FeedbackManage,
        FeedbackReview,
        FeedbackDelete,

        // Notifications
        NotificationsView,
        NotificationsManage,
        NotificationsSend,

        // Usage
        UsageView,
        UsageManage,
        UsageExport,

        // Audit
        AuditView,
        AuditExport,

        // System logs
        SystemLogsView,
        SystemLogsManage,
        SystemLogsDelete,

        // Settings
        SettingsView,
        SettingsManage,

        // Feature flags
        FeatureFlagsView,
        FeatureFlagsManage,

        // Dashboard
        DashboardView
    ];
}