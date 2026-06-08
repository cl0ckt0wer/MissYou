using System;
using System.IO;
using CodingAgentTui;
using Xunit;

namespace CodingAgentTui.Tests;

public sealed class CommandProcessorTests {
    [Fact]
    public void ProcessInput_HelpCommandShowsAvailableCommands() {
        var state = new AgentState();
        var processor = new CommandProcessor(state, new FakeRunner());

        processor.ProcessInput("/help");

        Assert.Contains("Available commands:", state.Output);
        Assert.Contains("/run <command>   Run shell command in current repository.", state.Output);
        Assert.Contains("/cat <path>      Show file contents from workspace.", state.Output);
    }

    [Fact]
    public void ProcessInput_RunWithoutCommandReturnsError() {
        var state = new AgentState();
        var processor = new CommandProcessor(state, new FakeRunner());

        processor.ProcessInput("/run");

        Assert.Contains("No command provided. Example: /run dotnet --version", state.Output);
    }

    [Fact]
    public void ProcessInput_RunCommandInvokesRunner() {
        var state = new AgentState();
        var runner = new FakeRunner("ok");
        var processor = new CommandProcessor(state, runner);

        processor.ProcessInput("/run dotnet --version");

        Assert.Equal("dotnet --version", runner.LastCommand);
        Assert.Contains("Running: dotnet --version", state.Output);
        Assert.Contains("ok", state.Output);
    }

    [Fact]
    public void ProcessInput_CatCommandShowsFileContents() {
        var tempFile = Path.Combine(Path.GetTempPath(), $"CodingAgentTuiTests-{Guid.NewGuid()}.txt");
        File.WriteAllText(tempFile, "alpha\nbeta\r\n");

        try {
            var state = new AgentState();
            var processor = new CommandProcessor(state, new FakeRunner());

            processor.ProcessInput($"/cat {tempFile}");

            Assert.Contains($"--- {Path.GetFullPath(tempFile)} ---", state.Output);
            Assert.Contains("   1: alpha", state.Output);
            Assert.Contains("   2: beta", state.Output);
        }
        finally {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public void ProcessInput_ListDirectoryOutputsEntries() {
        var tempDir = Path.Combine(Path.GetTempPath(), $"CodingAgentTuiTests-{Guid.NewGuid()}");
        Directory.CreateDirectory(tempDir);
        File.WriteAllText(Path.Combine(tempDir, "sample.txt"), "demo");
        Directory.CreateDirectory(Path.Combine(tempDir, "nested"));

        try {
            var state = new AgentState();
            var processor = new CommandProcessor(state, new FakeRunner());

            processor.ProcessInput($"/ls {tempDir}");

            Assert.Contains($"Listing: {Path.GetFullPath(tempDir)}", state.Output);
            Assert.Contains("  sample.txt", state.Output);
            Assert.Contains("  nested", state.Output);
        }
        finally {
            Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public void ProcessInput_ClearResetsState() {
        var state = new AgentState();
        state.AppendConversation("temp");
        state.AppendOutput("temp");
        var processor = new CommandProcessor(state, new FakeRunner());

        processor.ProcessInput("/clear");

        Assert.Single(state.Conversation);
        Assert.Single(state.Output);
        Assert.Equal("Ready. Type /help for commands or ask a coding task.", state.Conversation[0]);
        Assert.Equal("Output and notes appear here.", state.Output[0]);
    }

    [Fact]
    public void ProcessInput_UnknownCommandRoutesToAgentStub() {
        var state = new AgentState();
        var agentLoop = new FakeAgentLoop();
        var processor = new CommandProcessor(state, new FakeRunner(), agentLoop);

        processor.ProcessInput("summarize this repo");

        Assert.Equal("summarize this repo", agentLoop.LastMessage);
        Assert.Contains("Routing to fake-provider agent loop...", state.Output);
        Assert.Contains("fake final", state.Output);
        Assert.Contains("Provider: Fake | Tools: 3 enabled | State: Completed", state.AgentStatus, StringComparison.Ordinal);
        Assert.Single(state.Trace);
    }

    [Fact]
    public void ProcessInput_AgentLoopExceptionIsHandledGracefully() {
        var state = new AgentState();
        var processor = new CommandProcessor(state, new FakeRunner(), new FailingAgentLoop());

        processor.ProcessInput("summarize this repo");

        Assert.Contains(state.Output, line => line.Contains("Agent run failed:", StringComparison.Ordinal));
        Assert.Equal("Provider: Agent | Tools: 0 enabled | State: CompletedWithError", state.AgentStatus);
        Assert.Single(state.Trace);
    }

    [Fact]
    public void ProcessInput_TraceAllShowsAllRuns() {
        var state = new AgentState();
        state.AppendTrace(new TraceEvent("run1", 1, "run1-01", TraceEventKind.UserMessage, "first"));
        state.AppendTrace(new TraceEvent("run2", 1, "run2-01", TraceEventKind.UserMessage, "second"));
        var processor = new CommandProcessor(state, new FakeRunner(), new FakeAgentLoop());

        processor.ProcessInput("/trace all");

        Assert.True(state.ShowAllTraceRuns);
        Assert.Contains("Trace view: all runs (2).", state.Output, StringComparer.Ordinal);
    }

    [Fact]
    public void ProcessInput_TraceLatestSelectsLatestRun() {
        var state = new AgentState();
        state.AppendTrace(new TraceEvent("run1", 1, "run1-01", TraceEventKind.UserMessage, "first"));
        state.AppendTrace(new TraceEvent("run2", 1, "run2-01", TraceEventKind.UserMessage, "second"));
        state.SelectAllTraceRuns();
        var processor = new CommandProcessor(state, new FakeRunner(), new FakeAgentLoop());

        processor.ProcessInput("/trace latest");

        Assert.False(state.ShowAllTraceRuns);
        Assert.Equal("run2", state.SelectedTraceRunId);
        Assert.Contains("Trace view: run run2.", state.Output, StringComparer.Ordinal);
    }

    [Fact]
    public void ProcessInput_TraceMissingRunReportsNotFound() {
        var state = new AgentState();
        state.AppendTrace(new TraceEvent("run1", 1, "run1-01", TraceEventKind.UserMessage, "first"));
        var processor = new CommandProcessor(state, new FakeRunner(), new FakeAgentLoop());

        processor.ProcessInput("/trace nope");

        Assert.Contains("Trace run not found: nope", state.Output, StringComparer.Ordinal);
    }

    [Fact]
    public void ProcessInput_LogCommandShowsCurrentLogPath() {
        var tempDir = Path.Combine(Path.GetTempPath(), $"CodingAgentTuiCommandProcessorTests-{Guid.NewGuid()}");
        Directory.CreateDirectory(tempDir);

        try {
            using var logger = FileAppLogger.CreateDefault(tempDir);
            var state = new AgentState();
            var processor = new CommandProcessor(state, new FakeRunner(), new FakeAgentLoop(), logger);

            processor.ProcessInput("/log");

            Assert.Contains($"Session log: {logger.LogPath}", state.Output, StringComparer.Ordinal);
        }
        finally {
            Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public void ProcessInput_AgentRunWritesTraceEventsToLog() {
        var tempDir = Path.Combine(Path.GetTempPath(), $"CodingAgentTuiCommandProcessorTests-{Guid.NewGuid()}");
        Directory.CreateDirectory(tempDir);

        try {
            using var logger = FileAppLogger.CreateDefault(tempDir);
            var state = new AgentState();
            var processor = new CommandProcessor(state, new FakeRunner(), new FakeAgentLoop(), logger);

            processor.ProcessInput("summarize this repo");

            var log = File.ReadAllText(logger.LogPath);
            Assert.Contains("\"category\":\"agent\"", log, StringComparison.Ordinal);
            Assert.Contains("\"message\":\"run completed\"", log, StringComparison.Ordinal);
            Assert.Contains("\"category\":\"trace\"", log, StringComparison.Ordinal);
            Assert.Contains("\"eventId\":\"run1-01\"", log, StringComparison.Ordinal);
        }
        finally {
            Directory.Delete(tempDir, true);
        }
    }

    private sealed class FakeRunner(string result = "") : ICommandRunner {
        public string LastCommand { get; private set; } = string.Empty;
        public string Result { get; } = result;

        public string Run(string command) {
            LastCommand = command;
            return Result;
        }
    }

    private sealed class FakeAgentLoop : IAgentLoop {
        public string LastMessage { get; private set; } = string.Empty;

        public AgentRunResult Run(string userMessage, CancellationToken cancellationToken = default) {
            LastMessage = userMessage;
            return new AgentRunResult(
                "run1",
                "fake final",
                "Fake",
                3,
                "Completed",
                [
                    new TraceEvent("run1", 1, "run1-01", TraceEventKind.UserMessage, userMessage)
                ]);
        }
    }

    private sealed class FailingAgentLoop : IAgentLoop {
        public AgentRunResult Run(string userMessage, CancellationToken cancellationToken = default) {
            throw new InvalidOperationException("fake loop failed");
        }
    }
}
