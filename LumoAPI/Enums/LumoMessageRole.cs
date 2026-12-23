using System.Text.Json.Serialization;

namespace LumoAPI.Enums;

public enum LumoMessageRole
{
    [JsonStringEnumMemberName("system")]
    System,

    [JsonStringEnumMemberName("user")]
    User,

    [JsonStringEnumMemberName("assistant")]
    Assistant
}
