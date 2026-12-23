using System.Text.Json.Serialization;
using LumoAPI.Enums;

namespace LumoAPI.Models;

public sealed class ChatCompletionMessage
{
    [JsonPropertyName("role")]
    public LumoMessageRole Role { get; init; }

    [JsonPropertyName("content")]
    public string Content { get; init; } = string.Empty;

    public static ChatCompletionMessage System(string text) =>
        new() { Role = LumoMessageRole.System, Content = text };

    public static ChatCompletionMessage User(string text) =>
        new() { Role = LumoMessageRole.User, Content = text };

    public static ChatCompletionMessage Assistant(string text) =>
        new() { Role = LumoMessageRole.Assistant, Content = text };
}