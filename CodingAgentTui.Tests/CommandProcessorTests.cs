using System;
using System.IO;
using CodingAgentTui;
using Xunit;

namespace CodingAgentTui.Tests;

public sealed class CommandProcessorTests
{
    [Fact]
    public void ProcessInput_HelpCommandShowsAvailableCommands()
    {
        var state = new AgentState();
        var processor = new CommandProcessor(state, new FakeRunner());

        processor.ProcessInput("/help");

        Assert.Contains("Available commands:", state.Output);
        Assert.Contains("/run <command>   Run shell command in current repository.", state.Output);
        Assert.Contains("/cat <path>      Show file contents from workspace.", state.Output);
    }

    [Fact]
    public void ProcessInput_RunWithoutCommandReturnsError()
    {
        var state = new AgentState();
        var processor = new CommandProcessor(state, new FakeRunner());

        processor.ProcessInput("/run");

        Assert.Contains("No command provided. Example: /run dotnet --version", state.Output);
    }

    [Fact]
    public void ProcessInput_RunCommandInvokesRunner()
    {
        var state = new AgentState();
        var runner = new FakeRunner("ok");
        var processor = new CommandProcessor(state, runner);

        processor.ProcessInput("/run dotnet --version");

        Assert.Equal("dotnet --version", runner.LastCommand);
        Assert.Contains("Running: dotnet --version", state.Output);
        Assert.Contains("ok", state.Output);
    }

    [Fact]
    public void ProcessInput_CatCommandShowsFileContents()
    {
        var tempFile = Path.Combine(Path.GetTempPath(), $"CodingAgentTuiTests-{Guid.NewGuid()}.txt");
        File.WriteAllText(tempFile, "alpha\nbeta\r\n");

        try
        {
            var state = new AgentState();
            var processor = new CommandProcessor(state, new FakeRunner());

            processor.ProcessInput($"/cat {tempFile}");

            Assert.Contains($"--- {Path.GetFullPath(tempFile)} ---", state.Output);
            Assert.Contains("   1: alpha", state.Output);
            Assert.Contains("   2: beta", state.Output);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public void ProcessInput_ListDirectoryOutputsEntries()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"CodingAgentTuiTests-{Guid.NewGuid()}");
        Directory.CreateDirectory(tempDir);
        File.WriteAllText(Path.Combine(tempDir, "sample.txt"), "demo");
        Directory.CreateDirectory(Path.Combine(tempDir, "nested"));

        try
        {
            var state = new AgentState();
            var processor = new CommandProcessor(state, new FakeRunner());

            processor.ProcessInput($"/ls {tempDir}");

            Assert.Contains($"Listing: {Path.GetFullPath(tempDir)}", state.Output);
            Assert.Contains("  sample.txt", state.Output);
            Assert.Contains("  nested", state.Output);
        }
        finally
        {
            Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public void ProcessInput_ClearResetsState()
    {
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
    public void ProcessInput_UnknownCommandRoutesToAgentStub()
    {
        var state = new AgentState();
        var processor = new CommandProcessor(state, new FakeRunner());

        processor.ProcessInput("summarize this repo");

        Assert.Contains("Routing to code agent...", state.Output);
        Assert.Contains("Received request: summarize this repo", state.Output);
        Assert.Contains("No external model is connected yet. Add your coding model integration here.", state.Output);
    }

    private sealed class FakeRunner(string result = "") : ICommandRunner
    {
        public string LastCommand { get; private set; } = string.Empty;
        public string Result { get; } = result;

        public string Run(string command)
        {
            LastCommand = command;
            return Result;
        }
    }
}
