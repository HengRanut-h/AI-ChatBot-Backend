$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

if (-not (Test-Path .\AiChatbot.sln)) {
    dotnet new sln -n AiChatbot
}

$projects = @(
    ".\src\AiChatbot.Domain\AiChatbot.Domain.csproj",
    ".\src\AiChatbot.Application\AiChatbot.Application.csproj",
    ".\src\AiChatbot.Persistence\AiChatbot.Persistence.csproj",
    ".\src\AiChatbot.Infrastructure\AiChatbot.Infrastructure.csproj",
    ".\src\AiChatbot.Api\AiChatbot.Api.csproj",
    ".\src\AiChatbot.Worker\AiChatbot.Worker.csproj"
)

foreach ($project in $projects) {
    dotnet sln .\AiChatbot.sln add $project 2>$null
}

dotnet tool restore
dotnet restore
dotnet build
