using AiChatbot.Domain.Common.Entities;

namespace AiChatbot.Domain.Modules.Models.Entities;

public sealed class ModelConfiguration : AuditableEntity
{
    public Guid ModelId { get; private set; }
    public AiModel Model { get; private set; } = null!;
    public string Name { get; private set; } = "Default";
    public decimal Temperature { get; private set; } = 0.7m;
    public decimal TopP { get; private set; } = 1m;
    public int? TopK { get; private set; }
    public int MaximumOutputTokens { get; private set; } = 1024;
    public decimal FrequencyPenalty { get; private set; }
    public decimal PresencePenalty { get; private set; }
    public string? StopSequencesJson { get; private set; }
    public string? SystemPrompt { get; private set; }
    public bool IsDefault { get; private set; }
    private ModelConfiguration() { }
    public static ModelConfiguration Create(Guid modelId, string name, decimal temperature, int maxTokens, bool isDefault = false) => new() { ModelId = modelId, Name = name.Trim(), Temperature = temperature, MaximumOutputTokens = maxTokens, IsDefault = isDefault };
    public void Update(
        string name,
        decimal temperature,
        decimal topP,
        int? topK,
        int maximumOutputTokens,
        decimal frequencyPenalty,
        decimal presencePenalty,
        string? stopSequencesJson,
        string? systemPrompt)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Configuration name is required.", nameof(name));
        if (temperature is < 0 or > 2) throw new ArgumentOutOfRangeException(nameof(temperature));
        if (topP is < 0 or > 1) throw new ArgumentOutOfRangeException(nameof(topP));
        if (topK is <= 0) throw new ArgumentOutOfRangeException(nameof(topK));
        if (maximumOutputTokens <= 0) throw new ArgumentOutOfRangeException(nameof(maximumOutputTokens));

        Name = name.Trim();
        Temperature = temperature;
        TopP = topP;
        TopK = topK;
        MaximumOutputTokens = maximumOutputTokens;
        FrequencyPenalty = frequencyPenalty;
        PresencePenalty = presencePenalty;
        StopSequencesJson = string.IsNullOrWhiteSpace(stopSequencesJson) ? null : stopSequencesJson.Trim();
        SystemPrompt = string.IsNullOrWhiteSpace(systemPrompt) ? null : systemPrompt.Trim();
        MarkUpdated();
    }

    public void SetDefault(bool value) { IsDefault = value; MarkUpdated(); }
}
