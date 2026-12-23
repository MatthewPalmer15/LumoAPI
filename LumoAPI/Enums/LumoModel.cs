using System.Text.Json.Serialization;

namespace LumoAPI.Enums;

public enum LumoModel
{
    [JsonStringEnumMemberName("lumo-lite")]
    Lite,

    [JsonStringEnumMemberName("lumo-max")]
    Max
}
