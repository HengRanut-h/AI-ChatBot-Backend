using AiChatbot.Application.Abstractions.Authentication;
using AiChatbot.Domain.Modules.Identity.Entities;
using Microsoft.AspNetCore.Identity;

namespace AiChatbot.Infrastructure.Authentication;

public sealed class PasswordService : IPasswordService
{
    private readonly PasswordHasher<User> _hasher = new();
    public string Hash(User user, string password) => _hasher.HashPassword(user, password);
    public bool Verify(User user, string passwordHash, string password)
        => _hasher.VerifyHashedPassword(user, passwordHash, password) != PasswordVerificationResult.Failed;
}
