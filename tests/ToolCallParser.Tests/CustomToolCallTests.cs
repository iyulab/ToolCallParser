namespace ToolCallParser.Tests;

/// <summary>
/// Custom tools take plain text instead of JSON arguments. A call of one is read like any other, and a call of a type
/// the parser does not know is reported, never left out: the caller owes the model a result for each call.
/// </summary>
public class CustomToolCallTests
{
    private const string Custom = """{"id":"call_a","type":"custom","custom":{"name":"code","input":"print(\"한글\")\n"}}""";
    private const string Function = """{"id":"call_b","type":"function","function":{"name":"get_weather","arguments":"{\"city\":\"Paris\"}"}}""";

    private static string Chat(string calls) =>
        """{"choices":[{"message":{"role":"assistant","content":null,"tool_calls":[""" + calls + "]}}]}";

    public static TheoryData<string> CustomCalls() =>
    [
        Chat(Custom),
        $$"""{"tool_calls":[{{Custom}}]}""",
        """{"output":[{"type":"reasoning"},{"type":"custom_tool_call","id":"ctc_1","call_id":"call_a","name":"code","input":"print(\"한글\")\n","status":"completed"}]}""",
        """{"type":"custom_tool_call","id":"ctc_1","call_id":"call_a","name":"code","input":"print(\"한글\")\n"}""",
    ];

    [Theory]
    [MemberData(nameof(CustomCalls))]
    public void ACustomToolCall_IsReadWithItsText(string json)
    {
        Assert.Equal(Provider.OpenAI, ToolCallParserFactory.DetectProvider(json));
        Assert.True(ToolCallParserFactory.HasToolCalls(json));
        var call = Assert.Single(ToolCallParserFactory.Parse(json));
        Assert.Equal("call_a", call.Id);
        Assert.Equal("code", call.Name);
        Assert.Equal("print(\"한글\")\n", call.CustomInput);
        Assert.Equal(call.CustomInput, call.GetArgument<string>("input"));
    }

    [Fact]
    public void CustomAndFunctionCallsInOneMessage_AreBothRead_InOrder()
    {
        var calls = ToolCallParserFactory.Parse(Chat($"{Custom},{Function}"));

        Assert.Equal(["call_a", "call_b"], calls.Select(c => c.Id));
        Assert.Null(calls[1].CustomInput);
    }

    [Fact]
    public void ACallOfAnUnknownType_IsAFormatExceptionNamingIt()
    {
        var json = Chat(Function + """,{"id":"call_c","type":"hologram","hologram":{"name":"x"}}""");

        Assert.True(ToolCallParserFactory.HasToolCalls(json));
        var ex = Assert.Throws<FormatException>(() => ToolCallParserFactory.Parse(json));
        Assert.Contains("call_c", ex.Message);
        Assert.Contains("hologram", ex.Message);
    }

    [Fact]
    public void AnEntryThatIsNoCall_IsNotReportedAsOne()
    {
        var json = Chat("""{"id":"call_d","type":"function","function":{}}""");

        Assert.False(ToolCallParserFactory.HasToolCalls(json));
        Assert.Empty(ToolCallParserFactory.Parse(json));
    }

    [Fact]
    public void ACustomCallInAStreamingChunk_WaitsForTheWholeMessage()
    {
        const string chunk = """{"choices":[{"delta":{"tool_calls":[{"index":0,"id":"call_a","type":"custom","custom":{"name":"code","input":"pri"}}]}}]}""";

        Assert.False(ToolCallParserFactory.HasToolCalls(chunk));
        Assert.Empty(ToolCallParserFactory.Parse(chunk));
    }
}
