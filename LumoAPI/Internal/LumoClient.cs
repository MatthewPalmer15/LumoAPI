using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using LumoAPI.Enums;
using LumoAPI.Models;
using LumoAPI.Internal.Helpers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using JsonSerializer = System.Text.Json.JsonSerializer;

namespace LumoAPI.Internal;

internal sealed class LumoClient : ILumoClient
{
    private const string MissingApiKeyErrorMessage = "Lumo API key is missing.";
    private const string UnableToFetchErrorMessage = "Lumo API returned an empty response.";

    private readonly HttpClient _httpClient;
    private readonly LumoOptions _options;
    private readonly ILumoPromptEngine _lumoPromptEngine;
    private readonly ILumoChatStore? _chatStore;
    private readonly ILumoMemoryEngine? _lumoMemoryEngine;

    public LumoClient(
        HttpClient httpClient,
        IOptions<LumoOptions> options,
        ILumoPromptEngine lumoPromptEngine,
        IServiceProvider services)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(lumoPromptEngine);
        ArgumentNullException.ThrowIfNull(services);

        _httpClient = httpClient;
        _options = options.Value;
        _lumoPromptEngine = lumoPromptEngine;
        _chatStore = services.GetService<ILumoChatStore>();
        _lumoMemoryEngine = services.GetService<ILumoMemoryEngine>();
    }

    private const string UnableToParseDataErrorMessage = "Unable to parse data into allocated object";
    private const string UnableToFindChatErrorMessage = "Unable to find existing messages";
    private const string ChatStoreMissingErrorMessage = "Chat history requires a chat store to be registered.";
    private const string UnsuccessfulResponseErrorMessage = "Unable to fetch data from the API";

    private async Task<List<ChatCompletionMessage>> GetMessagesAsync(Guid lumoChatId, CancellationToken cancellationToken)
    {
        if (_chatStore is null)
            return [];

        var messages = await _chatStore.GetMessagesAsync(lumoChatId, cancellationToken);
        return messages.ToList();
    }

    public async Task<T?> PromptDataAsync<T>(string prompt, LumoPromptOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        return (await PromptAsync<T>(prompt, options, cancellationToken)).Data;
    }

    public async Task<LumoPromptResult<T>> PromptAsync<T>(string prompt, LumoPromptOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var originalPrompt = prompt;
        prompt = await _lumoPromptEngine.Sanitize<T>(prompt);

        if (options == null)
        {
            var basicResponse = await PromptAsync(new ChatCompletionRequest
            {
                Messages = [ChatCompletionMessage.User(prompt)],
                Model = LumoModel.Lite,
                ReasoningEffort = LumoReasoningEffort.None
            }, cancellationToken);

            if (!basicResponse.Succeeded || string.IsNullOrWhiteSpace(basicResponse.Text))
                return LumoPromptResult<T>.Fail(basicResponse.Errors ?? [UnsuccessfulResponseErrorMessage]);

            try
            {
                var data = JsonSerializer.Deserialize<T>(basicResponse?.Text ?? "");
                return LumoPromptResult<T>.Success(data);
            }
            catch (JsonException)
            {
                return LumoPromptResult<T>.Fail([UnableToParseDataErrorMessage]);
            }
        }

        var messages = new List<ChatCompletionMessage>();
        if (options.LumoChatId.HasValue)
        {
            if (_chatStore is null)
                return LumoPromptResult<T>.Fail([ChatStoreMissingErrorMessage]);

            var savedMessages = await GetMessagesAsync(options.LumoChatId.Value, cancellationToken);
            if (savedMessages.Count <= 0)
                return LumoPromptResult<T>.Fail([UnableToFindChatErrorMessage]);

            messages.AddRange(savedMessages);
        }

        if (options.UseMemory && _lumoMemoryEngine is not null)
        {
            var relevantMemories = await _lumoMemoryEngine.GetRelevantMemoriesAsync(originalPrompt, options.MemoryLimit, cancellationToken);
            if (relevantMemories.Count > 0)
            {
                messages.Insert(0, ChatCompletionMessage.System(_lumoMemoryEngine.BuildMemoryMessage(relevantMemories)));
            }
        }

        messages.Add(ChatCompletionMessage.User(prompt));

        var response = await PromptAsync(new ChatCompletionRequest
        {
            Model = options.Model,
            Messages = messages,
            ReasoningEffort = options.ReasoningEffort
        }, cancellationToken);

        if (!response.Succeeded || string.IsNullOrWhiteSpace(response.Text))
            return LumoPromptResult<T>.Fail(response.Errors ?? [UnsuccessfulResponseErrorMessage]);

        var responseText = response.Text;
        var canPersistChat = _chatStore is not null && !options.DoNotSaveChat;
        if (!canPersistChat)
        {
            if (options.UseMemory)
                await ExtractMemoriesSafelyAsync(originalPrompt, responseText, options.LumoChatId, cancellationToken);

            try
            {
                var data = JsonSerializer.Deserialize<T>(response?.Text ?? "");
                return LumoPromptResult<T>.Success(data);
            }
            catch (JsonException)
            {
                return LumoPromptResult<T>.Fail([UnableToParseDataErrorMessage]);
            }
        }

        var currentDateTime = DateTimeOffset.UtcNow;
        if (!options.LumoChatId.HasValue)
        {
            options.LumoChatId = await _chatStore!.CreateChatAsync(
                prompt,
                options.Model,
                currentDateTime,
                cancellationToken);
        }
        else
        {
            await _chatStore!.UpdateChatAsync(options.LumoChatId.Value, currentDateTime, cancellationToken);
        }

        await _chatStore.SaveTurnAsync(
            options.LumoChatId.Value,
            prompt,
            responseText,
            currentDateTime,
            cancellationToken);

        if (options.UseMemory)
            await ExtractMemoriesSafelyAsync(originalPrompt, responseText, options.LumoChatId, cancellationToken);

        try
        {
            var data = JsonSerializer.Deserialize<T>(response?.Text ?? "");
            return LumoPromptResult<T>.Success(data);
        }
        catch (JsonException)
        {
            return LumoPromptResult<T>.Fail([UnableToParseDataErrorMessage]);
        }
    }
    
    public async Task<ChatCompletionResponse> PromptAsync(ChatCompletionRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Messages);

        if (string.IsNullOrWhiteSpace(_options.ApiKey))
            throw new InvalidOperationException(MissingApiKeyErrorMessage);

        var httpRequest = new HttpRequestMessage(HttpMethod.Post, "chat/completions");
        httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.ApiKey);
        httpRequest.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        httpRequest.Content = new StringContent(JsonSerializer.Serialize(request, JsonHelper.Options), Encoding.UTF8, "application/json");

        var response = await _httpClient.SendAsync(httpRequest, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            var errorBody = await response.Content.ReadAsStringAsync(cancellationToken);
            return new ChatCompletionResponse { Succeeded = false, Errors = [errorBody] };
        }

        var content = await response.Content.ReadFromJsonAsync<ChatCompletionResponse>(JsonHelper.Options, cancellationToken);
        if (content is null)
            return new ChatCompletionResponse { Succeeded = false, Errors = [UnableToFetchErrorMessage] };

        content.Succeeded = true;
        return content;
    }

    private async Task ExtractMemoriesSafelyAsync(string prompt, string responseText, Guid? chatId, CancellationToken cancellationToken)
    {
        if (_lumoMemoryEngine is null)
            return;

        try
        {
            await _lumoMemoryEngine.ExtractAndSaveAsync(this, prompt, responseText, chatId, cancellationToken);
        }
        catch (Exception)
        {
            // Memory extraction is best-effort and must not fail the main prompt.
        }
    }
    
    public async Task<ModelsResponse> GetModelsAsync(CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(_options.ApiKey))
            throw new InvalidOperationException(MissingApiKeyErrorMessage);

        var httpRequest = new HttpRequestMessage(HttpMethod.Get, "models");
        httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.ApiKey);
        httpRequest.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        var response = await _httpClient.SendAsync(httpRequest, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            var errorBody = await response.Content.ReadAsStringAsync(cancellationToken);
            return new ModelsResponse { Succeeded = false, Errors = [errorBody] };
        }

        var content = await response.Content.ReadFromJsonAsync<ModelsResponse>(JsonHelper.Options, cancellationToken);
        if (content is null)
            return new ModelsResponse { Succeeded = false, Errors = [UnableToFetchErrorMessage] };

        content.Succeeded = true;
        return content;
    }
}
