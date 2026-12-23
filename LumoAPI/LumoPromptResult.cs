namespace LumoAPI;

public sealed class LumoPromptResult<T>
{
    private LumoPromptResult()
    {

    }
    
    public bool Succeeded { get; set; }
    public IReadOnlyList<string> Errors { get; set; } = [];
    public T? Data { get; set; }

    public static LumoPromptResult<T> Success(T? data) =>
        new LumoPromptResult<T> { Succeeded = true, Errors = [], Data = data };
    
    public static LumoPromptResult<T> Fail(List<string> errors) =>
        new LumoPromptResult<T> { Succeeded = false, Errors = errors };
}