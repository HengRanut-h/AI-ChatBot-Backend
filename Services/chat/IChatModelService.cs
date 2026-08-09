namespace AiChatbot.Api.Services;

public interface IChatModelService
{
    Task<string> GenerateReplyAsync(
        string message,
        CancellationToken cancellationToken = default
    );
}