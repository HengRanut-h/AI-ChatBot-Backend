namespace AiChatbot.Infrastructure.Authentication;
public sealed class JwtOptions
{
    public const string SectionName = "Jwt";
    public string Issuer { get; set; } = "AiChatbot.Api";
    public string Audience { get; set; } = "AiChatbot.Web";
    public string SecretKey { get; set; } = string.Empty;
    public int AccessTokenMinutes { get; set; } = 15;
    public int RefreshTokenDays { get; set; } = 30;
}
