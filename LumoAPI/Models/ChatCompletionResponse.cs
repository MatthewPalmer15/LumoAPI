using System.Text.Json.Serialization;

namespace LumoAPI.Models;

public sealed class ChatCompletionResponse : LumoApiResponse
{
    [JsonPropertyName("id")]
    public string? Id { get; init; }

    [JsonPropertyName("model")]
    public string? Model { get; init; }

    [JsonPropertyName("choices")]
    public IReadOnlyList<Choice> Choices { get; init; } = [];

    [JsonPropertyName("usage")]
    public TokenUsage? Usage { get; init; }

    [JsonIgnore]
    public string? Text => Choices.Count > 0 ? Choices[0].Message?.Content : null;

    public sealed class Choice
    {
        [JsonPropertyName("index")]
        public int Index { get; init; }

        [JsonPropertyName("message")]
        public ChatCompletionMessage? Message { get; init; }

        [JsonPropertyName("finish_reason")]
        public string? FinishReason { get; init; }
    }

    public sealed class TokenUsage
    {
        [JsonPropertyName("prompt_tokens")]
        public int PromptTokens { get; init; }

        [JsonPropertyName("completion_tokens")]
        public int CompletionTokens { get; init; }

        [JsonPropertyName("total_tokens")]
        public int TotalTokens { get; init; }
    }
}
