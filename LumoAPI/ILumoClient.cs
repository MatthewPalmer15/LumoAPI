using LumoAPI.Models;

namespace LumoAPI;

public interface ILumoClient
{
    Task<T?> PromptDataAsync<T>(string prompt, LumoPromptOptions? options = null, CancellationToken cancellationToken = default);
    Task<LumoPromptResult<T>> PromptAsync<T>(string prompt, LumoPromptOptions? options = null, CancellationToken cancellationToken = default);
    Task<ChatCompletionResponse> PromptAsync(ChatCompletionRequest request, CancellationToken cancellationToken = default);
    Task<ModelsResponse> GetModelsAsync(CancellationToken cancellationToken = default);
}
