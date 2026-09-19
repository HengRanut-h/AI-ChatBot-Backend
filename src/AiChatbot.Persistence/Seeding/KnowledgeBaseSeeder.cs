using AiChatbot.Domain.Modules.Knowledge.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AiChatbot.Persistence.Seeding;

public sealed class KnowledgeBaseSeeder(
    ApplicationDbContext db,
    ILogger<KnowledgeBaseSeeder> logger)
{
    public async Task SeedAsync(
        CancellationToken cancellationToken = default)
    {
        // =========================================================
        // 1. GET USERS
        // =========================================================

        var userIds = await db.Users
            .AsNoTracking()
            .Select(user => user.Id)
            .ToListAsync(cancellationToken);

        if (userIds.Count == 0)
        {
            logger.LogWarning(
                "Knowledge-base seeding skipped because no users exist.");

            return;
        }

        // =========================================================
        // 2. DEMO KNOWLEDGE BASE DATA
        // =========================================================

        var seedData = new[]
        {
            new KnowledgeBaseSeedItem(
                "C# Programming",
                """
                C# programming knowledge including syntax, OOP,
                LINQ, collections, exception handling, async/await,
                interfaces, generics and advanced C# concepts.
                """),

            new KnowledgeBaseSeedItem(
                "ASP.NET Core",
                """
                ASP.NET Core knowledge including Web API,
                controllers, middleware, dependency injection,
                authentication, authorization, JWT, SignalR,
                validation and REST API development.
                """),

            new KnowledgeBaseSeedItem(
                "Entity Framework Core",
                """
                Entity Framework Core knowledge including DbContext,
                entities, relationships, LINQ queries, migrations,
                tracking, transactions, pagination and MySQL integration.
                """),

            new KnowledgeBaseSeedItem(
                "Angular",
                """
                Angular knowledge including standalone components,
                signals, routing, reactive forms, HTTP services,
                interceptors, guards, state management and SignalR.
                """),

            new KnowledgeBaseSeedItem(
                "AI Chatbot Documentation",
                """
                Documentation for the AI Chatbot application including
                Angular, ASP.NET Core, SignalR, MySQL, llama.cpp,
                Qwen models, Knowledge Bases, embeddings and RAG.
                """),

            new KnowledgeBaseSeedItem(
                "Clean Architecture",
                """
                Software architecture knowledge covering Domain,
                Application, Infrastructure, Persistence and API layers,
                dependency inversion, CQRS, DDD and maintainable
                application design.
                """),

            new KnowledgeBaseSeedItem(
                "MySQL Database",
                """
                MySQL knowledge including database design, tables,
                relationships, indexes, queries, joins, transactions,
                performance optimization and integration with EF Core.
                """),

            new KnowledgeBaseSeedItem(
                "RAG and Vector Search",
                """
                Retrieval-Augmented Generation knowledge including
                document extraction, chunking, embeddings,
                similarity search, vector search, context retrieval
                and AI response generation.
                """)
        };

        // =========================================================
        // 3. SEED FOR EXISTING USERS
        // =========================================================

        var addedCount = 0;

        foreach (var userId in userIds)
        {
            // -----------------------------------------------------
            // Get existing names first.
            // This makes the seeder idempotent.
            // -----------------------------------------------------

            var existingNames = await db.KnowledgeBases
                .AsNoTracking()
                .Where(
                    knowledgeBase =>
                        knowledgeBase.OwnerUserId == userId)
                .Select(
                    knowledgeBase =>
                        knowledgeBase.Name)
                .ToListAsync(cancellationToken);

            var existingNameSet =
                existingNames.ToHashSet(
                    StringComparer.OrdinalIgnoreCase);

            foreach (var seedItem in seedData)
            {
                if (existingNameSet.Contains(seedItem.Name))
                {
                    continue;
                }

                var knowledgeBase =
                    KnowledgeBase.Create(
                        seedItem.Name,
                        userId,
                        seedItem.Description);

                db.KnowledgeBases.Add(
                    knowledgeBase);

                existingNameSet.Add(
                    seedItem.Name);

                addedCount++;
            }
        }

        // =========================================================
        // 4. SAVE
        // =========================================================

        if (addedCount == 0)
        {
            logger.LogInformation(
                "Knowledge-base seed data already exists.");

            return;
        }

        await db.SaveChangesAsync(
            cancellationToken);

        logger.LogInformation(
            "Knowledge-base seeding completed. Added {Count} records.",
            addedCount);
    }

    private sealed record KnowledgeBaseSeedItem(
        string Name,
        string Description);
}