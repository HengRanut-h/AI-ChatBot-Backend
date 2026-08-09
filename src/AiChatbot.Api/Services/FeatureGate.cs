using AiChatbot.Application.Common.Exceptions;
using AiChatbot.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AiChatbot.Api.Services;

public sealed class FeatureGate(ApplicationDbContext db)
{
    public async Task EnsureEnabledAsync(string key, CancellationToken cancellationToken)
    {
        var flag = await db.FeatureFlags.AsNoTracking().FirstOrDefaultAsync(x => x.Key == key, cancellationToken);
        if (flag is not null && !flag.IsEnabled)
            throw new ForbiddenException($"Feature '{key}' is currently disabled.");
    }
}
