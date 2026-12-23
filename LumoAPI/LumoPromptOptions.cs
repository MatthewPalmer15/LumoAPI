using LumoAPI.Enums;

namespace LumoAPI;

public sealed class LumoPromptOptions
{
    public LumoModel Model { get; set; } = LumoModel.Lite;
    public LumoReasoningEffort ReasoningEffort { get; set; } = LumoReasoningEffort.None;
    public Guid? LumoChatId { get; set; }
    public bool DoNotSaveChat { get; set; }
    public bool UseMemory { get; set; }
    public int MemoryLimit { get; set; } = 10;
}