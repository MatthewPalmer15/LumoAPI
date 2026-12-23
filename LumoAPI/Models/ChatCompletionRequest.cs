using System.Text.Json;
using System.Text.Json.Serialization;
using LumoAPI.Enums;
using LumoAPI.Internal.Helpers;

namespace LumoAPI.Models;

public sealed class ChatCompletionRequest
{
    [JsonPropertyName("model")]
    public LumoModel? Model { get; set; }

    [JsonPropertyName("messages")]
    public required IReadOnlyList<ChatCompletionMessage> Messages { get; init; }

    [JsonPropertyName("reasoning_effort")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public LumoReasoningEffort? ReasoningEffort { get; init; }

    [JsonPropertyName("response_format")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Format? ResponseFormat { get; set; }

    [JsonPropertyName("max_tokens")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? MaxTokens { get; init; }
    
    public sealed class Format
    {
        [JsonPropertyName("type")]
        public LumoResponseFormatType Type { get; init; }

        [JsonPropertyName("json_schema")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public JsonSchema? JsonSchema { get; init; }

        public static Format JsonObject() =>
            new() { Type = LumoResponseFormatType.JsonObject };

        public static Format Schema(string name, JsonElement schema) =>
            new()
            {
                Type = LumoResponseFormatType.JsonSchema,
                JsonSchema = new JsonSchema { Name = name, Schema = schema }
            };

        public static Format Schema(string name, object schema, JsonSerializerOptions? options = null) =>
            Schema(name, JsonSerializer.SerializeToElement(schema, options ?? JsonHelper.Options));
    }

    public sealed class JsonSchema
    {
        [JsonPropertyName("name")]
        public required string Name { get; init; }

        [JsonPropertyName("schema")]
        public JsonElement Schema { get; init; }
    }
}
