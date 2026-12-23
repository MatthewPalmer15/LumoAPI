namespace LumoAPI;

public interface ILumoPromptEngine
{
    public Task<string> Sanitize<T>(string prompt);
}