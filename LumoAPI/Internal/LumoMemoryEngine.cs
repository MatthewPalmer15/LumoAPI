using System.Text.Json;
using System.Text.RegularExpressions;
using LumoAPI.Enums;
using LumoAPI.Models;
using LumoAPI.Internal.Helpers;

namespace LumoAPI.Internal;

internal sealed class LumoMemoryEngine : ILumoMemoryEngine
{
    private const int MaxSearchTerms = 12;
    private static readonly Regex SearchTermRegex = new(@"[\p{L}\p{N}]{3,}", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private readonly object _sync = new();
    private readonly List<LumoMemory> _memories = [];

    public Task<IReadOnlyList<LumoMemory>> GetRelevantMemoriesAsync(
        string prompt,
        int limit,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(prompt) || limit <= 0)
            return Task.FromResult<IReadOnlyList<LumoMemory>>([]);

        var terms = SearchTermRegex.Matches(prompt)
            .Select(match => match.Value)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(MaxSearchTerms)
            .Select(term => term.ToLowerInvariant())
            .ToArray();

        if (terms.Length == 0)
            return Task.FromResult<IReadOnlyList<LumoMemory>>([]);

        lock (_sync)
        {
            var memories = _memories
                .Where(memory => !memory.Deleted)
                .Select(memory => (Memory: memory, Score: ScoreMemory(memory, terms)))
                .Where(item => item.Score > 0)
                .OrderByDescending(item => item.Score)
                .ThenByDescending(item => item.Memory.UpdatedAt)
                .Take(limit)
                .Select(item => item.Memory)
                .ToList();

            return Task.FromResult<IReadOnlyList<LumoMemory>>(memories);
        }
    }

    public string BuildMemoryMessage(IReadOnlyList<LumoMemory> memories)
    {
        if (memories.Count == 0)
            return string.Empty;

        var memoryLines = memories.Select(memory =>
        {
            var details = new List<string>();
            if (!string.IsNullOrWhiteSpace(memory.Category))
                details.Add($"Category: {memory.Category}");
            if (memory.Tags.Count > 0)
                details.Add($"Tags: {string.Join(", ", memory.Tags)}");

            var metadata = details.Count == 0 ? string.Empty : $" ({string.Join("; ", details)})";
            return $"- {memory.Content}{metadata}";
        });

        return "Relevant stored memories for context:\n" + string.Join("\n", memoryLines);
    }

    public async Task ExtractAndSaveAsync(
        ILumoClient client,
        string prompt,
        string responseText,
        Guid? chatId,
        CancellationToken cancellationToken = default)
    {
        var relevantMemories = await GetRelevantMemoriesAsync(prompt, 10, cancellationToken);
        var existingMemoryContent = relevantMemories
            .Select(memory => memory.Content)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var existingMemoriesText = relevantMemories.Count == 0
            ? "None"
            : BuildMemoryMessage(relevantMemories);
        var extractionPrompt = $"""
            Extract only durable facts about the user that may be useful in future conversations from the following exchange.
            Do not repeat facts already represented by the existing memories. Do not infer sensitive facts that were not explicitly stated.
            Existing memories:
            {existingMemoriesText}

            User prompt:
            {prompt}

            Assistant response:
            {responseText}

            Return only a JSON array. Each item must have a string "content", an optional string "category", and a string-array "tags". Return [] if there are no useful memories.
            """;

        var response = await client.PromptAsync(new ChatCompletionRequest
        {
            Model = LumoModel.Lite,
            ReasoningEffort = LumoReasoningEffort.None,
            Messages =
            [
                ChatCompletionMessage.System("Extract concise, reusable user memories. Output a JSON array only."),
                ChatCompletionMessage.User(extractionPrompt)
            ]
        }, cancellationToken);

        if (!response.Succeeded || string.IsNullOrWhiteSpace(response.Text))
            return;

        List<ExtractedMemory>? extractedMemories;
        try
        {
            extractedMemories = JsonSerializer.Deserialize<List<ExtractedMemory>>(
                StripCodeFences(response.Text),
                JsonHelper.TypedOptions);
        }
        catch (JsonException)
        {
            return;
        }

        if (extractedMemories is null)
            return;

        var now = DateTimeOffset.UtcNow;
        lock (_sync)
        {
            foreach (var extractedMemory in extractedMemories)
            {
                var content = extractedMemory.Content?.Trim();
                if (string.IsNullOrWhiteSpace(content) || !existingMemoryContent.Add(content))
                    continue;

                var alreadyStored = _memories.Any(memory =>
                    !memory.Deleted &&
                    string.Equals(memory.Content, content, StringComparison.OrdinalIgnoreCase));
                if (alreadyStored)
                    continue;

                var category = string.IsNullOrWhiteSpace(extractedMemory.Category)
                    ? null
                    : extractedMemory.Category.Trim();
                if (category?.Length > 128)
                    category = category[..128];

                var tags = (extractedMemory.Tags ?? [])
                    .Where(tag => !string.IsNullOrWhiteSpace(tag))
                    .Select(tag => tag.Trim().ToLowerInvariant())
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();

                _memories.Add(new LumoMemory
                {
                    Id = Guid.NewGuid(),
                    Content = content,
                    Category = category,
                    Tags = tags,
                    LumoChatId = chatId,
                    CreatedAt = now,
                    UpdatedAt = now
                });
            }
        }
    }

    private static int ScoreMemory(LumoMemory memory, IReadOnlyList<string> terms)
    {
        var haystack = $"{memory.Content} {memory.Category}".ToLowerInvariant();
        var score = 0;
        foreach (var term in terms)
        {
            if (haystack.Contains(term, StringComparison.Ordinal))
                score++;
            if (memory.Tags.Any(tag => string.Equals(tag, term, StringComparison.OrdinalIgnoreCase)))
                score++;
        }

        return score;
    }

    private static string StripCodeFences(string text)
    {
        var trimmed = text.Trim();
        if (!trimmed.StartsWith("```", StringComparison.Ordinal))
            return trimmed;

        var firstLineBreak = trimmed.IndexOf('\n');
        if (firstLineBreak >= 0)
            trimmed = trimmed[(firstLineBreak + 1)..];

        if (trimmed.TrimEnd().EndsWith("```", StringComparison.Ordinal))
            trimmed = trimmed.TrimEnd()[..^3];

        return trimmed.Trim();
    }

    private sealed class ExtractedMemory
    {
        public string? Content { get; init; }
        public string? Category { get; init; }
        public List<string>? Tags { get; init; }
    }
}
