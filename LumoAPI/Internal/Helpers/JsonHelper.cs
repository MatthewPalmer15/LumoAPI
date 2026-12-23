using System.Text.Json;
using System.Text.Json.Serialization;

namespace LumoAPI.Internal.Helpers;

internal static class JsonHelper
{
    public static JsonSerializerOptions Options { get; } = CreateOptions();

    public static JsonSerializerOptions TypedOptions { get; } = CreateTypedOptions();

    private static JsonSerializerOptions CreateTypedOptions()
    {
        var options = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
        };

        options.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: true));
        return options;
    }

    private static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            PropertyNameCaseInsensitive = true,
        };

        options.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false));
        return options;
    }
}
