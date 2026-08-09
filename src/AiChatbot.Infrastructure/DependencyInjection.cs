using AiChatbot.Application.Abstractions.Ai;
using AiChatbot.Application.Abstractions.Authentication;
using AiChatbot.Application.Abstractions.Knowledge;
using AiChatbot.Application.Abstractions.Training;
using AiChatbot.Infrastructure.Ai;
using AiChatbot.Infrastructure.Authentication;
using AiChatbot.Infrastructure.Knowledge;
using AiChatbot.Infrastructure.Training;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace AiChatbot.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructureServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));
        services.AddSingleton<IPasswordService, PasswordService>();
        services.AddSingleton<ITokenService, JwtTokenService>();
        services.AddHttpClient("ai-local");
        services.AddSingleton<IChatModelService, ChatModelService>();
        services.AddSingleton<IEmbeddingService, SimpleEmbeddingService>();
        services.AddSingleton<IDocumentTextExtractor, DocumentTextExtractor>();
        services.AddSingleton<ITrainingRuntime, ExternalTrainingRuntime>();
        return services;
    }
}
