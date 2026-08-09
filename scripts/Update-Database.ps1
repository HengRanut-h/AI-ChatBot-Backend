$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

dotnet tool restore
dotnet tool run dotnet-ef database update `
  --project .\src\AiChatbot.Persistence\AiChatbot.Persistence.csproj `
  --startup-project .\src\AiChatbot.Api\AiChatbot.Api.csproj
