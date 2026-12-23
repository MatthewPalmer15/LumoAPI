using LumoAPI.Enums;
using LumoAPI.Models;

namespace LumoAPI;

public interface ILumoChatStore
{
    Task<IReadOnlyList<ChatCompletionMessage>> GetMessagesAsync(
        Guid lumoChatId,
        CancellationToken cancellationToken = default);

    Task<Guid> CreateChatAsync(
        string prompt,
        LumoModel model,
        DateTimeOffset timestamp,
        CancellationToken cancellationToken = default);

    Task UpdateChatAsync(
        Guid lumoChatId,
        DateTimeOffset timestamp,
        CancellationToken cancellationToken = default);

    Task SaveTurnAsync(
        Guid lumoChatId,
        string userContent,
        string assistantContent,
        DateTimeOffset timestamp,
        CancellationToken cancellationToken = default);
}
