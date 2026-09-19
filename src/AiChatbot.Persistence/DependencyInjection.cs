using AiChatbot.Persistence.Seeding;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace AiChatbot.Persistence;

public static class DependencyInjection
{
    public static IServiceCollection AddPersistenceServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // =====================================================
        // 1. CONNECTION STRING
        // =====================================================

        var connectionString =
            configuration.GetConnectionString(
                "DefaultConnection")
            ?? throw new InvalidOperationException(
                "ConnectionStrings:DefaultConnection is required.");

        // =====================================================
        // 2. APPLICATION DB CONTEXT
        // =====================================================

        services.AddDbContext<ApplicationDbContext>(
            options =>
            {
                options.UseMySql(
                    connectionString,
                    ServerVersion.AutoDetect(
                        connectionString),
                    mysql =>
                    {
                        mysql.MigrationsAssembly(
                            typeof(ApplicationDbContext)
                                .Assembly
                                .FullName);
                    });
            });

        // =====================================================
        // 3. DATABASE INITIALIZER
        // =====================================================
        //
        // Required because Program.cs uses:
        //
        // GetRequiredService<DbInitializer>()
        //
        // DbInitializer itself depends on:
        //
        // ApplicationDbContext
        // IPasswordService
        //
        // =====================================================

        services.AddScoped<DbInitializer>();
        
        services.AddScoped<KnowledgeBaseSeeder>();

        // =====================================================
        // 4. DATABASE HEALTH CHECK
        // =====================================================

        services
            .AddHealthChecks()
            .AddDbContextCheck<ApplicationDbContext>(
                "mysql");

        return services;
    }
}