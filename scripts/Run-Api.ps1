$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

dotnet run --project .\src\AiChatbot.Api\AiChatbot.Api.csproj --urls http://localhost:5000
