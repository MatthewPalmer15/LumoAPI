using LumoAPI.Enums;

namespace LumoAPI;

public sealed class LumoOptions
{
    public string ApiKey { get; set; } = string.Empty;
    public string BaseUrl { get; set; } = "https://lumo-api.proton.me/v1";
}
