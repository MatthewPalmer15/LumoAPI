namespace LumoAPI.Models;

public class LumoApiResponse
{
    public bool Succeeded { get; set; }
    public List<string>? Errors { get; set; }
}