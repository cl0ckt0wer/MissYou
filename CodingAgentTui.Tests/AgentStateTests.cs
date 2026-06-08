using CodingAgentTui;
using Xunit;

namespace CodingAgentTui.Tests;

public sealed class AgentStateTests {
    [Fact]
    public void ClearRestoresDefaultMessages() {
        var state = new AgentState();
        state.AppendConversation("temp");
        state.AppendOutput("temp");
        state.AppendTrace(new TraceEvent("run1", 1, "run1-01", TraceEventKind.UserMessage, "temp"));
        state.SetAgentStatus("Fake", 3, "Completed");

        state.Clear();

        Assert.Single(state.Conversation);
        Assert.Single(state.Output);
        Assert.Empty(state.Trace);
        Assert.Equal("Ready. Type /help for commands or ask a coding task.", state.Conversation[0]);
        Assert.Equal("Output and notes appear here.", state.Output[0]);
        Assert.Equal("Provider: Fake | Tools: 3 enabled | State: Idle", state.AgentStatus);
    }

    [Fact]
    public void AddLine_EnforcesMaximumLogSize() {
        var state = new AgentState();

        for (var i = 1; i <= AgentState.MaxLogLines + 5; i++) {
            state.AppendOutput($"line {i}");
        }

        Assert.Equal(AgentState.MaxLogLines, state.Output.Count);
        Assert.Equal("line 6", state.Output[0]);
        Assert.Equal($"line {AgentState.MaxLogLines + 5}", state.Output[^1]);
    }

    [Fact]
    public void AppendTrace_EnforcesMaximumTraceSize() {
        var state = new AgentState();

        for (var i = 1; i <= AgentState.MaxLogLines + 5; i++) {
            state.AppendTrace(new TraceEvent("run1", i, $"run1-{i:00}", TraceEventKind.UserMessage, $"line {i}"));
        }

        Assert.Equal(AgentState.MaxLogLines, state.Trace.Count);
        Assert.Equal("line 6", state.Trace[0].Summary);
        Assert.Equal($"line {AgentState.MaxLogLines + 5}", state.Trace[^1].Summary);
    }

    [Fact]
    public void AppendTrace_SelectsLatestRunByDefault() {
        var state = new AgentState();

        state.AppendTrace(new TraceEvent("run1", 1, "run1-01", TraceEventKind.UserMessage, "first"));
        state.AppendTrace(new TraceEvent("run2", 1, "run2-01", TraceEventKind.UserMessage, "second"));

        var visibleTrace = state.GetVisibleTraceEvents();

        Assert.Equal("run2", state.SelectedTraceRunId);
        Assert.False(state.ShowAllTraceRuns);
        Assert.Single(visibleTrace);
        Assert.Equal("second", visibleTrace[0].Summary);
    }

    [Fact]
    public void SelectAllTraceRuns_ShowsEveryRun() {
        var state = new AgentState();
        state.AppendTrace(new TraceEvent("run1", 1, "run1-01", TraceEventKind.UserMessage, "first"));
        state.AppendTrace(new TraceEvent("run2", 1, "run2-01", TraceEventKind.UserMessage, "second"));

        var selected = state.SelectAllTraceRuns();

        Assert.True(selected);
        Assert.True(state.ShowAllTraceRuns);
        Assert.Equal("all runs (2)", state.TraceViewDescription);
        Assert.Equal(2, state.GetVisibleTraceEvents().Count);
    }

    [Fact]
    public void SelectTraceRun_MatchesRunIdPrefix() {
        var state = new AgentState();
        state.AppendTrace(new TraceEvent("abc12345", 1, "abc12345-01", TraceEventKind.UserMessage, "first"));
        state.AppendTrace(new TraceEvent("def67890", 1, "def67890-01", TraceEventKind.UserMessage, "second"));

        var selected = state.SelectTraceRun("abc");

        Assert.True(selected);
        Assert.Equal("abc12345", state.SelectedTraceRunId);
        Assert.Single(state.GetVisibleTraceEvents());
        Assert.Equal("first", state.GetVisibleTraceEvents()[0].Summary);
    }
}
