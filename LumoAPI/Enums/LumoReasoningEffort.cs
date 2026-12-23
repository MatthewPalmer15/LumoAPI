using System.Text.Json.Serialization;

namespace LumoAPI.Enums;

public enum LumoReasoningEffort
{
    [JsonStringEnumMemberName("none")]
    None,

    [JsonStringEnumMemberName("medium")]
    Medium,

    [JsonStringEnumMemberName("high")]
    High,

    [JsonStringEnumMemberName("max")]
    Max
}
