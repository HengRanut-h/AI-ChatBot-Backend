namespace AiChatbot.Application.Common.Security;

public static class Permissions
{
    public const string UsersView = "users.view";
    public const string UsersManage = "users.manage";
    public const string RolesView = "roles.view";
    public const string RolesManage = "roles.manage";
    public const string ModelsView = "models.view";
    public const string ModelsManage = "models.manage";
    public const string KnowledgeView = "knowledge.view";
    public const string KnowledgeManage = "knowledge.manage";
    public const string TrainingView = "training.view";
    public const string TrainingManage = "training.manage";
    public const string SettingsManage = "settings.manage";
    public const string UsageView = "usage.view";
    public const string AuditView = "audit.view";
    public const string SystemLogsView = "systemlogs.view";

    public static readonly string[] All =
    [
        UsersView, UsersManage, RolesView, RolesManage, ModelsView, ModelsManage,
        KnowledgeView, KnowledgeManage, TrainingView, TrainingManage,
        SettingsManage, UsageView, AuditView, SystemLogsView
    ];
}
