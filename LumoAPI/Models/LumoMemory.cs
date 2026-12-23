namespace LumoAPI.Models;

public sealed class LumoMemory
{
    public Guid Id { get; set; }
    public bool Deleted { get; set; }
    public required string Content { get; set; }
    public string? Category { get; set; }
    public List<string> Tags { get; set; } = [];
    public Guid? LumoChatId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
