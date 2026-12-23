using System.Collections.Concurrent;
using LumoAPI.Enums;
using LumoAPI.Models;

namespace LumoAPI.Internal;

/// <summary>
/// Process-local chat store. Data is lost when the application stops.
/// </summary>
public sealed class LumoChatStore : ILumoChatStore
{
    private readonly ConcurrentDictionary<Guid, ChatRecord> _chats = new();

    public Task<IReadOnlyList<ChatCompletionMessage>> GetMessagesAsync(
        Guid lumoChatId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!_chats.TryGetValue(lumoChatId, out var chat))
            return Task.FromResult<IReadOnlyList<ChatCompletionMessage>>([]);

        lock (chat.Sync)
        {
            return Task.FromResult<IReadOnlyList<ChatCompletionMessage>>(chat.Messages.ToList());
        }
    }

    public Task<Guid> CreateChatAsync(
        string prompt,
        LumoModel model,
        DateTimeOffset timestamp,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var chatId = Guid.NewGuid();
        var chat = new ChatRecord
        {
            Title = TruncateTitle(prompt),
            Model = model,
            CreatedAt = timestamp,
            UpdatedAt = timestamp
        };

        _chats[chatId] = chat;
        return Task.FromResult(chatId);
    }

    public Task UpdateChatAsync(
        Guid lumoChatId,
        DateTimeOffset timestamp,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (_chats.TryGetValue(lumoChatId, out var chat))
        {
            lock (chat.Sync)
            {
                chat.UpdatedAt = timestamp;
            }
        }

        return Task.CompletedTask;
    }

    public Task SaveTurnAsync(
        Guid lumoChatId,
        string userContent,
        string assistantContent,
        DateTimeOffset timestamp,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var chat = _chats.GetOrAdd(lumoChatId, _ => new ChatRecord
        {
            CreatedAt = timestamp,
            UpdatedAt = timestamp
        });

        lock (chat.Sync)
        {
            chat.Messages.Add(ChatCompletionMessage.User(userContent));
            chat.Messages.Add(ChatCompletionMessage.Assistant(assistantContent));
            chat.UpdatedAt = timestamp;
        }

        return Task.CompletedTask;
    }

    private static string TruncateTitle(string prompt)
    {
        const int maxLength = 120;
        var trimmed = prompt.Trim();
        if (trimmed.Length <= maxLength)
            return trimmed;

        return trimmed[..maxLength].TrimEnd() + "…";
    }

    private sealed class ChatRecord
    {
        public object Sync { get; } = new();
        public string? Title { get; set; }
        public LumoModel Model { get; set; }
        public DateTimeOffset CreatedAt { get; set; }
        public DateTimeOffset UpdatedAt { get; set; }
        public List<ChatCompletionMessage> Messages { get; } = [];
    }
}
