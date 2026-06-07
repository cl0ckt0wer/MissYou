using CodingAgentTui;
using Xunit;

namespace CodingAgentTui.Tests;

public sealed class AgentStateTests
{
    [Fact]
    public void ClearRestoresDefaultMessages()
    {
        var state = new AgentState();
        state.AppendConversation("temp");
        state.AppendOutput("temp");

        state.Clear();

        Assert.Single(state.Conversation);
        Assert.Single(state.Output);
        Assert.Equal("Ready. Type /help for commands or ask a coding task.", state.Conversation[0]);
        Assert.Equal("Output and notes appear here.", state.Output[0]);
    }

    [Fact]
    public void AddLine_EnforcesMaximumLogSize()
    {
        var state = new AgentState();

        for (var i = 1; i <= AgentState.MaxLogLines + 5; i++)
        {
            state.AppendOutput($"line {i}");
        }

        Assert.Equal(AgentState.MaxLogLines, state.Output.Count);
        Assert.Equal("line 6", state.Output[0]);
        Assert.Equal($"line {AgentState.MaxLogLines + 5}", state.Output[^1]);
    }
}
