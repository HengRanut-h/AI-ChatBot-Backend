namespace AiChatbot.Application.Contracts.Authentication;

public sealed record RegisterRequest(string FirstName, string LastName, string Email, string Password, string ConfirmPassword);
public sealed record LoginRequest(string Email, string Password);
public sealed record RefreshRequest(string RefreshToken);
public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword, string ConfirmPassword);
public sealed record ForgotPasswordRequest(string Email);
public sealed record ResetPasswordRequest(string Token, string NewPassword, string ConfirmPassword);
public sealed record VerifyEmailRequest(string Token);
public sealed record AuthUserResponse(Guid Id, string FirstName, string LastName, string DisplayName, string Email, IReadOnlyList<string> Roles, IReadOnlyList<string> Permissions);
public sealed record AuthSessionResponse(AuthUserResponse User, string AccessToken, DateTimeOffset AccessTokenExpiresAtUtc, string RefreshToken, DateTimeOffset RefreshTokenExpiresAtUtc);
