using System.Text.Json;

namespace ToolCallParser;

/// <summary>
/// Represents a normalized tool call that works across all providers.
/// </summary>
public sealed record ToolCall
{
    /// <summary>
    /// The options <see cref="GetArguments{T}"/> and <see cref="GetArgument{T}"/> use when none are given: property names
    /// match case-insensitively, so JSON <c>location</c> binds to a C# <c>Location</c> property.
    /// </summary>
    public static JsonSerializerOptions DefaultArgumentOptions { get; } = new(JsonSerializerDefaults.Web);

    /// <summary>
    /// The id the provider gave the call, to be sent back with its result. A response without one gets a generated id,
    /// so that calls can still be told apart in your own code; see <see cref="HasGeneratedId"/>.
    /// </summary>
    public required string Id { get; init; }

    /// <summary>
    /// Whether <see cref="Id"/> was made here because the response carried none. The provider has never seen such an id.
    /// </summary>
    public bool HasGeneratedId => IsGeneratedId(Id);

    /// <summary>
    /// The name of the tool/function being called.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// The arguments for the tool call as a JSON object text. For a call of a custom tool, whose input is plain text, this
    /// is <c>{"input": "…"}</c>; <see cref="CustomInput"/> has the text itself.
    /// </summary>
    public required string Arguments { get; init; }

    /// <summary>
    /// The text the model passed to a custom tool (OpenAI <c>type: "custom"</c>, Responses <c>custom_tool_call</c>);
    /// <c>null</c> for a call with JSON arguments.
    /// </summary>
    public string? CustomInput { get; init; }

    /// <summary>
    /// Gets the arguments as a JsonDocument.
    /// </summary>
    public JsonDocument GetArgumentsAsJson()
    {
        return JsonDocument.Parse(Arguments);
    }

    /// <summary>
    /// Gets the arguments deserialized to the specified type — with <see cref="DefaultArgumentOptions"/> unless
    /// <paramref name="options"/> are given.
    /// </summary>
    public T? GetArguments<T>(JsonSerializerOptions? options = null)
    {
        return JsonSerializer.Deserialize<T>(Arguments, options ?? DefaultArgumentOptions);
    }

    /// <summary>
    /// Gets a specific argument value by name.
    /// </summary>
    public T? GetArgument<T>(string name, JsonSerializerOptions? options = null)
    {
        using var doc = GetArgumentsAsJson();
        if (doc.RootElement.TryGetProperty(name, out var element))
        {
            return element.Deserialize<T>(options ?? DefaultArgumentOptions);
        }

        return default;
    }

    /// <summary>
    /// Checks if an argument exists.
    /// </summary>
    public bool HasArgument(string name)
    {
        using var doc = GetArgumentsAsJson();
        return doc.RootElement.TryGetProperty(name, out _);
    }

    private const string GeneratedIdPrefix = "call_local_";

    /// <summary>An id for a call whose response carried none, recognisable as such after it was stored and read back.</summary>
    internal static string NewGeneratedId() => $"{GeneratedIdPrefix}{Guid.NewGuid():N}"[..29];

    internal static bool IsGeneratedId(string id) => id.StartsWith(GeneratedIdPrefix, StringComparison.Ordinal);
}

/// <summary>
/// Represents a tool call result to send back to the LLM.
/// </summary>
public sealed record ToolCallResult
{
    /// <summary>
    /// The ID of the tool call this result is for.
    /// </summary>
    public required string ToolCallId { get; init; }

    /// <summary>
    /// The name of the tool that was called.
    /// </summary>
    public string? ToolName { get; init; }

    /// <summary>
    /// The result content (can be any text/JSON).
    /// </summary>
    public required string Content { get; init; }

    /// <summary>
    /// Whether the tool execution was successful.
    /// </summary>
    public bool IsSuccess { get; init; } = true;

    /// <summary>
    /// Optional error message if the tool execution failed.
    /// </summary>
    public string? ErrorMessage { get; init; }

    /// <summary>
    /// Creates a successful tool result.
    /// </summary>
    public static ToolCallResult Success(string toolCallId, string content, string? toolName = null)
    {
        return new ToolCallResult
        {
            ToolCallId = toolCallId,
            ToolName = toolName,
            Content = content,
            IsSuccess = true
        };
    }

    /// <summary>
    /// Creates a failed tool result.
    /// </summary>
    public static ToolCallResult Failure(string toolCallId, string errorMessage, string? toolName = null)
    {
        return new ToolCallResult
        {
            ToolCallId = toolCallId,
            ToolName = toolName,
            Content = $"Error: {errorMessage}",
            IsSuccess = false,
            ErrorMessage = errorMessage
        };
    }
}
