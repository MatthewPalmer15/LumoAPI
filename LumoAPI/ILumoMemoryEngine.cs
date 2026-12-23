using LumoAPI.Models;

namespace LumoAPI;

public interface ILumoMemoryEngine
{
    Task<IReadOnlyList<LumoMemory>> GetRelevantMemoriesAsync(
        string prompt,
        int limit,
        CancellationToken cancellationToken = default);

    string BuildMemoryMessage(IReadOnlyList<LumoMemory> memories);

    Task ExtractAndSaveAsync(
        ILumoClient client,
        string prompt,
        string responseText,
        Guid? chatId,
        CancellationToken cancellationToken = default);
}
