$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

dotnet run --project .\src\AiChatbot.Worker\AiChatbot.Worker.csproj
