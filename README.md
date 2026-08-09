# AiChatbot Backend — ASP.NET Core 8 + MySQL + SignalR

This source package implements the backend foundation and functional APIs for the AiChatbot platform using Clean Architecture boundaries:

```text
AiChatbot.Domain          -> no project references
AiChatbot.Application     -> Domain
AiChatbot.Persistence     -> Application + Domain
AiChatbot.Infrastructure  -> Application + Domain
AiChatbot.Api             -> Application + Persistence + Infrastructure
AiChatbot.Worker          -> Application + Persistence + Infrastructure
```

The Angular application is intentionally kept outside this backend package at:

```text
D:\AI\projects\ai-chatbot-ui\AiChatbot.Web
```

Phase 9 (automated test suites, Docker, Nginx, production deployment, backup/restore) is intentionally NOT added yet. The project decision is to integrate the Angular UI first and return to Phase 9 afterward.

## Included backend modules

```text
Identity and Authentication
├── users
├── roles
├── permissions
├── JWT access tokens
├── refresh-token rotation
├── logout / logout-all
├── password reset
├── email verification token flow
├── account lockout
└── sessions

Conversations
├── create / list / read / update / soft-delete
├── search / filter / sort / pagination
├── pin / archive
├── share / unshare
└── Markdown export

Messages
├── create / list / edit / soft-delete
├── regenerate
├── stop generation
├── feedback
└── MySQL attachment storage

AI Integration
├── Mock provider
├── local OpenAI-compatible provider
├── synchronous generation
├── SSE provider streaming
├── SignalR /chat-hub streaming
├── stop-generation registry
├── usage records
└── RAG context injection

Model Management
├── model CRUD
├── activate / deactivate / set default
├── versions
├── model configurations
├── chunked model-artifact upload
├── per-chunk SHA-256 verification
├── complete-file SHA-256 verification
├── MySQL longblob chunks
└── streamed artifact download

Knowledge Base / RAG
├── knowledge-base CRUD
├── TXT / Markdown / CSV / JSON / JSONL / PDF / DOCX upload
├── extension + content-type + basic magic-byte validation
├── MySQL longblob document storage
├── worker text extraction
├── overlapping document chunks
├── deterministic local embedding baseline
├── cosine similarity search
└── source references

Training
├── JSON / JSONL / CSV dataset upload
├── MySQL longblob dataset storage
├── dataset parser and validation
├── training examples
├── training jobs
├── cancel / retry
├── Worker processing
├── external training runtime interface
├── output ModelVersion creation
└── output model-artifact chunking to MySQL

Administration
├── user management
├── role and permission management
├── feature flags
├── system settings
├── system prompts
├── feedback review
├── usage dashboard
├── audit logs
├── system logs
├── notifications
└── profile management
```

## Important implementation notes

1. All persistent application records are stored in MySQL.
2. Uploaded message attachments, knowledge documents, training datasets, and model artifact chunks use MySQL binary columns.
3. Temporary files are used only when an external AI/training runtime requires a physical file; they are not the authoritative application store.
4. `SimpleEmbeddingService` is a deterministic local baseline so RAG works before a real embedding model is installed. It is provider-independent and can later be replaced through `IEmbeddingService`.
5. `ExternalTrainingRuntime` does not fake machine-learning training. Configure a real local executable/script with `Training:ExecutablePath` when training is needed.
6. The mock model allows the whole chat flow to run without installing a real model.

---

# 1. Requirements

Use Windows PowerShell.

Required locally:

```text
.NET SDK 8
MySQL 8.x
PowerShell
```

Check:

```powershell
dotnet --version
mysql --version
```

---

# 2. Copy project

Recommended backend path:

```text
D:\AI\projects\AiChatbot
```

After copying this package there, open PowerShell:

```powershell
cd D:\AI\projects\AiChatbot
```

---

# 3. Restore tools and packages

```powershell
dotnet tool restore
dotnet restore
dotnet build
```

The included `.config/dotnet-tools.json` provides the local EF Core command-line tool.

---

# 4. Configure MySQL

Create the database:

```sql
CREATE DATABASE ai_chatbot
CHARACTER SET utf8mb4
COLLATE utf8mb4_unicode_ci;
```

Development connection string is configured in:

```text
src\AiChatbot.Api\appsettings.json
src\AiChatbot.Worker\appsettings.json
```

Example:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=localhost;Port=3306;Database=ai_chatbot;User=root;Password=YOUR_PASSWORD;"
  }
}
```

A safer local PowerShell override is:

```powershell
$env:ConnectionStrings__DefaultConnection = "Server=localhost;Port=3306;Database=ai_chatbot;User=root;Password=YOUR_PASSWORD;"
```

JWT secret override:

```powershell
$env:Jwt__SecretKey = "CHANGE_THIS_TO_A_LONG_RANDOM_DEVELOPMENT_SECRET_123456789"
```

Do not commit real production database passwords, JWT secrets, or model-provider API keys.

---

# 5. Create the first EF migration

Migration source files are intentionally generated on your development machine because this package cannot run the .NET SDK in its generation environment.

Run once:

```powershell
cd D:\AI\projects\AiChatbot

.\scripts\Create-Migration.ps1 -Name InitialCreate
```

Expected folder:

```text
src\AiChatbot.Persistence\Migrations\
```

Apply it:

```powershell
.\scripts\Update-Database.ps1
```

Or directly:

```powershell
dotnet tool run dotnet-ef database update `
  --project .\src\AiChatbot.Persistence\AiChatbot.Persistence.csproj `
  --startup-project .\src\AiChatbot.Api\AiChatbot.Api.csproj
```

---

# 6. Seed data

`DbInitializer` runs when the API starts and seeds:

```text
Admin role
User role
All permission codes
Development administrator
Default Mock Model
Default System Prompt
Feature flags
Chat.MaximumMessageLength setting
```

Development administrator:

```text
Email:    admin@aichatbot.local
Password: ChangeMe123!
```

Change this password immediately in any persistent development environment.

---

# 7. Run API

Terminal 1:

```powershell
cd D:\AI\projects\AiChatbot
.\scripts\Run-Api.ps1
```

Equivalent:

```powershell
dotnet run `
  --project .\src\AiChatbot.Api\AiChatbot.Api.csproj `
  --urls http://localhost:5000
```

Expected:

```text
http://localhost:5000
http://localhost:5000/swagger
http://localhost:5000/health
http://localhost:5000/chat-hub
```

Root check:

```powershell
Invoke-RestMethod http://localhost:5000/
```

---

# 8. Run Worker

Terminal 2:

```powershell
cd D:\AI\projects\AiChatbot
.\scripts\Run-Worker.ps1
```

The Worker handles pending knowledge documents and training jobs stored in MySQL.

---

# 9. Test login

```powershell
$loginBody = @{
    email = "admin@aichatbot.local"
    password = "ChangeMe123!"
} | ConvertTo-Json

$login = Invoke-RestMethod `
  -Method Post `
  -Uri "http://localhost:5000/api/v1/auth/login" `
  -ContentType "application/json" `
  -Body $loginBody

$login | ConvertTo-Json -Depth 10
$token = $login.data.accessToken
```

Expected response shape:

```json
{
  "success": true,
  "message": "Login completed successfully.",
  "data": {
    "user": {},
    "accessToken": "...",
    "refreshToken": "..."
  },
  "errors": null,
  "traceId": "..."
}
```

---

# 10. Test models

```powershell
$headers = @{
    Authorization = "Bearer $token"
}

Invoke-RestMethod `
  -Method Get `
  -Uri "http://localhost:5000/api/v1/models" `
  -Headers $headers |
ConvertTo-Json -Depth 10
```

Seeded model:

```text
Name:     Mock Model
Slug:     mock-model
Provider: Mock
```

---

# 11. Create a conversation

```powershell
$conversationBody = @{
    title = "My first AI chat"
} | ConvertTo-Json

$conversation = Invoke-RestMethod `
  -Method Post `
  -Uri "http://localhost:5000/api/v1/conversations" `
  -Headers $headers `
  -ContentType "application/json" `
  -Body $conversationBody

$conversation | ConvertTo-Json -Depth 10
$conversationId = $conversation.data.id
```

---

# 12. Test mock AI generation

```powershell
$aiBody = @{
    provider = "mock"
    model = "mock-model"
    temperature = 0.7
    maximumOutputTokens = 200
    conversationId = $conversationId
    messages = @(
        @{
            role = "user"
            content = "Explain dependency injection simply."
        }
    )
} | ConvertTo-Json -Depth 10

Invoke-RestMethod `
  -Method Post `
  -Uri "http://localhost:5000/api/v1/ai/generate" `
  -Headers $headers `
  -ContentType "application/json" `
  -Body $aiBody |
ConvertTo-Json -Depth 10
```

---

# 13. Angular integration

Angular development server:

```text
http://localhost:4200
```

Backend:

```text
http://localhost:5000
```

Recommended Angular proxy routes:

```text
/api       -> http://localhost:5000
/chat-hub  -> http://localhost:5000
/health    -> http://localhost:5000
```

REST base URL:

```text
/api/v1
```

SignalR Hub:

```text
/chat-hub
```

The SignalR hub supports:

```text
MessageStarted
MessageChunkReceived
MessageCompleted
MessageCancelled
MessageFailed
```

---

# 14. Local AI provider

The backend supports an OpenAI-compatible local endpoint through `ChatModelService`.

Configure:

```json
{
  "AiProviders": {
    "Local": {
      "BaseUrl": "http://127.0.0.1:8081/",
      "ApiKey": ""
    }
  }
}
```

It calls:

```text
POST /v1/chat/completions
```

Both non-streaming and `data:` SSE streaming are supported.

---

# 15. External training runtime

Configure:

```json
{
  "Training": {
    "ExecutablePath": "D:\\path\\to\\your-training-runner.exe"
  }
}
```

The Worker invokes it with:

```text
--dataset <temporary-dataset-path>
--job-id <training-job-guid>
```

The JSON training configuration is supplied through:

```text
AICHATBOT_TRAINING_CONFIG
```

A successful training runner may print:

```text
AICHATBOT_OUTPUT_MODEL=D:\path\to\trained-model.gguf
```

The Worker hashes the result, creates a ModelVersion, splits the model file into chunks, stores those chunks in MySQL, then removes the temporary runtime file.

---

# 16. Important database storage choices

```text
longblob
  MessageAttachment.BinaryData
  KnowledgeDocument.BinaryData
  TrainingDataset.BinaryData
  ModelArtifactChunk.BinaryData
  Embedding.VectorBinary

longtext
  chat/message content
  extracted document text
  prompt text
  error/log text

json
  model stop sequences
  document metadata
  training configuration
  training metrics
  feature configuration
```

UTC timestamps use `DateTimeOffset` and EF/MySQL date mappings.

---

# 17. Project structure

See:

```text
BACKEND-STRUCTURE.txt
API-ENDPOINTS.md
PHASES.md
FILE-MANIFEST.txt
```

---

# 18. Phase 9 status

Do not add Phase 9 yet.

After Angular UI integration is complete, return to:

```text
Unit tests
Integration tests
API tests
Angular tests
Docker
Nginx
Production configuration
Backup and restore
```
