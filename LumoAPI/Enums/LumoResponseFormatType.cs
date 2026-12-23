using System.Text.Json.Serialization;

namespace LumoAPI.Enums;

public enum LumoResponseFormatType
{
    [JsonStringEnumMemberName("json_object")]
    JsonObject,

    [JsonStringEnumMemberName("json_schema")]
    JsonSchema
}
