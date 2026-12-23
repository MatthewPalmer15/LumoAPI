using System.Text.Json.Serialization;

namespace LumoAPI.Models;

public sealed class ModelsResponse : LumoApiResponse
{
    [JsonPropertyName("object")]
    public string? Object { get; init; }

    [JsonPropertyName("data")]
    public IReadOnlyList<Model> Data { get; init; } = [];

    public sealed class Model
    {
        [JsonPropertyName("object")]
        public string? Object { get; init; }

        [JsonPropertyName("id")]
        public string? Id { get; init; }

        [JsonPropertyName("name")]
        public string? Name { get; init; }

        [JsonPropertyName("description")]
        public string? Description { get; init; }

        [JsonPropertyName("max_context_length")]
        public int MaxContextLength { get; init; }

        [JsonPropertyName("archived")]
        public bool Archived { get; init; }

        [JsonPropertyName("capabilities")]
        public Capabilities? Capabilities { get; init; }
    }

    public sealed class Capabilities
    {
        [JsonPropertyName("completion_chat")]
        public bool CompletionChat { get; init; }

        [JsonPropertyName("function_calling")]
        public bool FunctionCalling { get; init; }

        [JsonPropertyName("vision")]
        public bool Vision { get; init; }
    }
}
