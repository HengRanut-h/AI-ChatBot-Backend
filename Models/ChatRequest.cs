using System.ComponentModel.DataAnnotations;

namespace AiChatbot.Api.Models;

public sealed class ChatRequest
{
    public Guid? ConversationId { get; set; }

    [Required(ErrorMessage = "Message is required.")]
    [StringLength(
        10_000,
        MinimumLength = 1,
        ErrorMessage = "Message must contain between 1 and 10,000 characters."
    )]
    public string Message { get; set; } = string.Empty;
}