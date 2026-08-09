using AiChatbot.Domain.Modules.Identity.Entities;
namespace AiChatbot.Application.Abstractions.Authentication;
public interface IPasswordService
{
    string Hash(User user, string password);
    bool Verify(User user, string passwordHash, string password);
}
