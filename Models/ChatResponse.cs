namespace AiChatbot.Api.Models;

public sealed class ChatResponse
{
    public Guid ConversationId { get; set; }

    public Guid UserMessageId { get; set; }

    public Guid AssistantMessageId { get; set; }

    public string Reply { get; set; } = string.Empty;
}