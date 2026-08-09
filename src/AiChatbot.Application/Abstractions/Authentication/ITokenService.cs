using AiChatbot.Domain.Modules.Identity.Entities;
namespace AiChatbot.Application.Abstractions.Authentication;
public sealed record AccessTokenResult(string Token, DateTimeOffset ExpiresAtUtc);
public sealed record RefreshTokenResult(string RawToken, string TokenHash, DateTimeOffset ExpiresAtUtc);
public interface ITokenService
{
    AccessTokenResult CreateAccessToken(User user, IReadOnlyCollection<string> roles, IReadOnlyCollection<string> permissions);
    RefreshTokenResult CreateRefreshToken();
    string HashRefreshToken(string rawToken);
}
