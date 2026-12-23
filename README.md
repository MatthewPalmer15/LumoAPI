# LumoAPI

LumoAPI is a .NET 10 client for the [Proton Lumo](https://lumo-api.proton.me/v1) chat completions API. It sends prompts, returns typed JSON, and keeps conversation history and memories in process memory.

Use it from an ASP.NET Core app or any host that supports `Microsoft.Extensions.DependencyInjection`.

## What it does

- Calls Lumo `POST /chat/completions` with a bearer API key
- Lists available models with `GET /models`
- Supports `lumo-lite` and `lumo-max`, plus reasoning effort
- Turns a prompt into a typed C# object by asking the model for JSON that matches that type
- Registers the client, prompt engine, in-memory chat store, and in-memory memory engine with one DI call
- Continues a conversation from a saved chat id
- Loads relevant memories into later prompts and extracts new memories after a reply

Chats and memories live in memory for the lifetime of the process. They are cleared when the application stops.

## Requirements

- .NET 10
- A Lumo API key

The library uses these packages:

- `Microsoft.Extensions.Configuration`
- `Microsoft.Extensions.DependencyInjection`
- `Microsoft.Extensions.Http`
- `Microsoft.Extensions.Options.ConfigurationExtensions`

## Add the library

Reference the project from your application:

```xml
<ItemGroup>
  <ProjectReference Include="..\LumoAPI\LumoAPI\LumoAPI.csproj" />
</ItemGroup>
```

Public types live in these namespaces:

- `LumoAPI` — client, options, and DI registration
- `LumoAPI.Enums` — models, roles, and reasoning values
- `LumoAPI.Models` — request, response, and memory types

## Configuration

Store the API key in configuration or user secrets. Keep it out of source control.

The configuration section name is `LumoSettings`:

```json
{
  "LumoSettings": {
    "ApiKey": "your-lumo-api-key",
    "BaseUrl": "https://lumo-api.proton.me/v1"
  }
}
```

| Setting | Default | Meaning |
| --- | --- | --- |
| `ApiKey` | empty | Bearer token for the Lumo API |
| `BaseUrl` | `https://lumo-api.proton.me/v1` | API root, including the version prefix |

You can also set the same values in code:

```csharp
services.AddLumo(options =>
{
    options.ApiKey = builder.Configuration["LumoSettings:ApiKey"]!;
    options.BaseUrl = "https://lumo-api.proton.me/v1";
});
```

`BaseUrl` must be set. The HTTP client uses a 30 second timeout.

## Register services

```csharp
using LumoAPI;

builder.Services.AddLumo(builder.Configuration);
```

`AddLumo` registers:

- `ILumoClient`
- the prompt engine used for typed JSON replies
- an in-memory `ILumoChatStore`
- an in-memory `ILumoMemoryEngine`

Then inject `ILumoClient` wherever you need to send prompts.

To use a different store, register your own implementation after `AddLumo`:

```csharp
builder.Services.AddLumo(builder.Configuration);
builder.Services.AddSingleton<ILumoChatStore, MyChatStore>();
builder.Services.AddSingleton<ILumoMemoryEngine, MyMemoryEngine>();
```

## Send a prompt

### Typed JSON

`PromptAsync<T>` rewrites the prompt so the model returns JSON matching `T`, then deserializes the reply.

```csharp
using LumoAPI;
using LumoAPI.Models;

public sealed class WeatherAnswer
{
    public string City { get; set; } = string.Empty;
    public string Summary { get; set; } = string.Empty;
}

var result = await lumo.PromptAsync<WeatherAnswer>("Summarise the weather in Glasgow.");

if (!result.Succeeded)
{
    // result.Errors
}

WeatherAnswer? answer = result.Data;
```

`PromptDataAsync<T>` returns only the deserialized value:

```csharp
WeatherAnswer? answer = await lumo.PromptDataAsync<WeatherAnswer>(
    "Summarise the weather in Glasgow.");
```

When you omit `LumoPromptOptions`, the client uses `lumo-lite`, no reasoning, and does not save the chat.

### Conversations and memory

Pass `LumoPromptOptions` to choose a model, keep a chat, or use memory:

```csharp
using LumoAPI;
using LumoAPI.Enums;

var options = new LumoPromptOptions
{
    Model = LumoModel.Max,
    ReasoningEffort = LumoReasoningEffort.Medium,
    UseMemory = true,
    MemoryLimit = 10
};

var result = await lumo.PromptAsync<WeatherAnswer>(
    "What should I wear today?",
    options);

Guid? chatId = options.LumoChatId;
```

After a successful saved call, `options.LumoChatId` contains the chat id. Reuse it to continue the conversation:

```csharp
options.LumoChatId = chatId;
var followUp = await lumo.PromptAsync<WeatherAnswer>("And tomorrow?", options);
```

Set `DoNotSaveChat = true` to skip saving that turn. Memory extraction can still run when `UseMemory` is true.

If you pass a `LumoChatId` and the store has no messages for that id, the call fails.

### Raw chat completions

Use `PromptAsync(ChatCompletionRequest)` when you want to supply the full message list yourself:

```csharp
using LumoAPI.Enums;
using LumoAPI.Models;

var response = await lumo.PromptAsync(new ChatCompletionRequest
{
    Model = LumoModel.Lite,
    ReasoningEffort = LumoReasoningEffort.None,
    Messages =
    [
        ChatCompletionMessage.System("Answer briefly."),
        ChatCompletionMessage.User("Name three rivers in Scotland.")
    ]
});

if (response.Succeeded)
{
    string? text = response.Text;
}
```

You can also ask the API for a JSON object or schema:

```csharp
request.ResponseFormat = ChatCompletionRequest.Format.JsonObject();
```

Raw requests send exactly the messages you provide. They do not load history, save chats, or extract memories.

### List models

Use `GetModelsAsync` to fetch the models currently offered by the API:

```csharp
var models = await lumo.GetModelsAsync();

if (models.Succeeded)
{
    foreach (var model in models.Data.Where(item => !item.Archived))
    {
        // model.Id, model.Name, model.MaxContextLength, model.Capabilities
    }
}
```

Skip models where `Archived` is true.

## Prompt options

| Property | Default | Meaning |
| --- | --- | --- |
| `Model` | `Lite` | `LumoModel.Lite` or `LumoModel.Max` |
| `ReasoningEffort` | `None` | `None`, `Medium`, `High`, or `Max` |
| `LumoChatId` | `null` | Existing chat to continue. Set after a new chat is saved |
| `DoNotSaveChat` | `false` | Skip writing the turn to the chat store |
| `UseMemory` | `false` | Load relevant memories and extract new ones after the reply |
| `MemoryLimit` | `10` | Maximum memories to attach to the prompt |

## How chat history works

When you call `PromptAsync<T>` with `LumoPromptOptions` and `DoNotSaveChat` is false:

1. If `LumoChatId` is set, earlier messages for that chat are loaded.
2. The new user prompt and assistant reply are saved.
3. A new chat id is written back to `options.LumoChatId`.

The built-in store keeps this data in memory.

## How memory works

When `UseMemory` is true:

1. The memory engine searches stored memories for terms from the prompt.
2. Matching memories are added as a system message.
3. After the reply, the client asks Lumo to extract durable facts and saves any new ones.

Memory extraction is best-effort. A failure there does not fail the original prompt.

## Models and reasoning

| Model | API value |
| --- | --- |
| `LumoModel.Lite` | `lumo-lite` |
| `LumoModel.Max` | `lumo-max` |

Call `GetModelsAsync` for the current model list, descriptions, context window sizes, and capabilities.

Reasoning effort values sent to the API are `none`, `medium`, `high`, and `max`.

## Notes

- A missing API key throws `InvalidOperationException` when a request is sent.
- An empty `BaseUrl` throws when the HTTP client is created.
- Typed prompts include a generated JSON schema based on `T`.
- In-memory chats and memories are shared across the process and cleared on restart.
