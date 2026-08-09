using AiChatbot.Api.Data;
using AiChatbot.Api.Entities;
using AiChatbot.Api.Models;
using AiChatbot.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AiChatbot.Api.Controllers;

[ApiController]
[Route("api/chat")]
public sealed class ChatController(
    AiChatDbContext dbContext,
    IChatModelService chatModelService,
    ILogger<ChatController> logger
) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<ChatResponse>> SendMessage(
        [FromBody] ChatRequest request,
        CancellationToken cancellationToken
    )
    {
        string content = request.Message.Trim();

        Conversation conversation;

        if (request.ConversationId.HasValue)
        {
            conversation =
                await dbContext.Conversations
                    .FirstOrDefaultAsync(
                        item =>
                            item.Id ==
                            request.ConversationId.Value,
                        cancellationToken
                    )
                ?? throw new KeyNotFoundException(
                    "Conversation was not found."
                );
        }
        else
        {
            conversation = new Conversation
            {
                Title = CreateTitle(content)
            };

            dbContext.Conversations.Add(conversation);
        }

        var userMessage = new ChatMessage
        {
            ConversationId = conversation.Id,
            Role = "user",
            Content = content
        };

        conversation.UpdatedAtUtc = DateTimeOffset.UtcNow;

        dbContext.ChatMessages.Add(userMessage);

        await dbContext.SaveChangesAsync(cancellationToken);

        try
        {
            string reply =
                await chatModelService.GenerateReplyAsync(
                    content,
                    cancellationToken
                );

            var assistantMessage = new ChatMessage
            {
                ConversationId = conversation.Id,
                Role = "assistant",
                Content = reply
            };

            conversation.UpdatedAtUtc = DateTimeOffset.UtcNow;

            dbContext.ChatMessages.Add(assistantMessage);

            await dbContext.SaveChangesAsync(cancellationToken);

            return Ok(new ChatResponse
            {
                ConversationId = conversation.Id,
                UserMessageId = userMessage.Id,
                AssistantMessageId = assistantMessage.Id,
                Reply = reply
            });
        }
        catch (Exception exception)
        {
            logger.LogError(
                exception,
                "AI generation failed for conversation {ConversationId}.",
                conversation.Id
            );

            return Problem(
                title: "AI generation error",
                detail: "The chatbot could not generate an answer.",
                statusCode: StatusCodes.Status502BadGateway
            );
        }
    }

    [HttpGet("{conversationId:guid}/messages")]
    public async Task<IActionResult> GetMessages(
        Guid conversationId,
        CancellationToken cancellationToken
    )
    {
        bool conversationExists =
            await dbContext.Conversations.AnyAsync(
                item => item.Id == conversationId,
                cancellationToken
            );

        if (!conversationExists)
        {
            return NotFound(new
            {
                message = "Conversation was not found."
            });
        }

        var messages =
            await dbContext.ChatMessages
                .AsNoTracking()
                .Where(
                    message =>
                        message.ConversationId == conversationId
                )
                .OrderBy(message => message.CreatedAtUtc)
                .Select(message => new
                {
                    message.Id,
                    message.Role,
                    message.Content,
                    message.CreatedAtUtc
                })
                .ToListAsync(cancellationToken);

        return Ok(new
        {
            conversationId,
            messages
        });
    }

    private static string CreateTitle(string message)
    {
        const int maximumLength = 60;

        if (message.Length <= maximumLength)
        {
            return message;
        }

        return $"{message[..maximumLength]}...";
    }
}