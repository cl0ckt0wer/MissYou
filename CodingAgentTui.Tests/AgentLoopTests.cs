using System;
using System.IO;
using System.Linq;
using CodingAgentTui;
using Xunit;

namespace CodingAgentTui.Tests;

public sealed class AgentLoopTests {
    [Fact]
    public void Run_SummarizeRepoRecordsSevenEventFakeProviderTrace() {
        using var repo = RepoLikeTempDirectory.Create();
        var loop = AgentLoop.CreateDefault(repo.Root);

        var result = loop.Run("summarize this repo");

        Assert.Equal("Fake", result.ProviderName);
        Assert.Equal(3, result.EnabledToolCount);
        Assert.Equal("Completed", result.State);
        Assert.Equal("This repo is a small .NET TUI coding-agent starter with app and test projects.", result.FinalMessage);
        Assert.Equal(7, result.TraceEvents.Count);

        Assert.Collection(
            result.TraceEvents,
            trace => Assert.Equal(TraceEventKind.UserMessage, trace.Kind),
            trace => Assert.Equal(TraceEventKind.ProviderRequest, trace.Kind),
            trace => Assert.Equal(TraceEventKind.ToolCallRequested, trace.Kind),
            trace => Assert.Equal(TraceEventKind.ToolStarted, trace.Kind),
            trace => Assert.Equal(TraceEventKind.ToolResult, trace.Kind),
            trace => Assert.Equal(TraceEventKind.ProviderRequest, trace.Kind),
            trace => Assert.Equal(TraceEventKind.AssistantMessage, trace.Kind));

        Assert.Equal("tool-1", result.TraceEvents[2].ToolCallId);
        Assert.Contains("CodingAgentTui/", result.TraceEvents[4].Details, StringComparison.Ordinal);
        Assert.Contains("MissYou.slnx", result.TraceEvents[4].Details, StringComparison.Ordinal);
        Assert.Contains("[REQ]", result.TraceEvents[1].ToDisplayLine(), StringComparison.Ordinal);
        Assert.Contains("[DONE]", result.TraceEvents[^1].ToDisplayLine(), StringComparison.Ordinal);
    }

    [Fact]
    public void Run_CancelledBeforeProviderReturnsVisibleTrace() {
        using var cancellationTokenSource = new CancellationTokenSource();
        cancellationTokenSource.Cancel();
        var loop = AgentLoop.CreateDefault(Directory.GetCurrentDirectory());

        var result = loop.Run("summarize this repo", cancellationTokenSource.Token);

        Assert.Equal("Cancelled", result.State);
        var cancelled = Assert.Single(result.TraceEvents.Where(trace => trace.Kind == TraceEventKind.Cancelled));
        Assert.Equal("run_cancelled", cancelled.ErrorCode);
        Assert.Contains("[CANCEL]", cancelled.ToDisplayLine(), StringComparison.Ordinal);
    }

    [Fact]
    public void Run_ReadReadmeRecordsReadFileTrace() {
        using var repo = RepoLikeTempDirectory.Create();
        var loop = AgentLoop.CreateDefault(repo.Root);

        var result = loop.Run("read the README");

        Assert.Equal("Completed", result.State);
        Assert.Contains("I read the file.", result.FinalMessage, StringComparison.Ordinal);
        Assert.Equal("read_file(path: CodingAgentTui/README.md)", result.TraceEvents[2].Summary);
        Assert.Contains("Trace Workbench", result.TraceEvents[4].Details, StringComparison.Ordinal);
    }

    [Fact]
    public void CreateDefault_ResolvesRepositoryRootFromNestedProjectDirectory() {
        using var repo = RepoLikeTempDirectory.Create();
        var nestedProjectDirectory = Path.Combine(repo.Root, "CodingAgentTui");
        var loop = AgentLoop.CreateDefault(nestedProjectDirectory);

        var result = loop.Run("read the README");

        Assert.Equal("Completed", result.State);
        Assert.Contains("Trace Workbench", result.TraceEvents[4].Details, StringComparison.Ordinal);
    }

    [Fact]
    public void Run_SearchAgentRecordsSearchTextTrace() {
        using var repo = RepoLikeTempDirectory.Create();
        var loop = AgentLoop.CreateDefault(repo.Root);

        var result = loop.Run("search for agent");

        Assert.Equal("Completed", result.State);
        Assert.Contains("I searched the repo.", result.FinalMessage, StringComparison.Ordinal);
        Assert.Equal("search_text(pattern: agent, path: .)", result.TraceEvents[2].Summary);
        Assert.Contains("agents.md", result.TraceEvents[4].Details, StringComparison.Ordinal);
    }

    [Fact]
    public void Run_CancelledDuringProviderCallRecordsCancelledTrace() {
        using var cancellationTokenSource = new CancellationTokenSource(TimeSpan.FromMilliseconds(20));
        var loop = new AgentLoop(
            new BlockingProvider(),
            new SuccessfulToolRegistry(),
            new AgentLoopOptions {
                ProviderTimeout = TimeSpan.FromSeconds(5)
            });

        var result = loop.Run("summarize this repo", cancellationTokenSource.Token);

        Assert.Equal("Cancelled", result.State);
        Assert.Contains(result.TraceEvents, trace => trace.Kind == TraceEventKind.Cancelled);
        Assert.Contains(result.TraceEvents, trace => trace.ErrorCode == "run_cancelled");
    }

    [Fact]
    public void Run_ProviderTimeoutRecordsTimedOutTrace() {
        var loop = new AgentLoop(
            new BlockingProvider(),
            new SuccessfulToolRegistry(),
            new AgentLoopOptions {
                ProviderTimeout = TimeSpan.FromMilliseconds(20)
            });

        var result = loop.Run("summarize this repo");

        Assert.Equal("TimedOut", result.State);
        var timeout = Assert.Single(result.TraceEvents.Where(trace => trace.Kind == TraceEventKind.TimedOut));
        Assert.Equal("provider_timed_out", timeout.ErrorCode);
        Assert.Contains("[TIMEOUT]", timeout.ToDisplayLine(), StringComparison.Ordinal);
    }

    [Fact]
    public void Run_ToolTimeoutRecordsTimedOutTrace() {
        var loop = new AgentLoop(
            new SingleToolCallProvider("slow_tool"),
            new BlockingToolRegistry(),
            new AgentLoopOptions {
                ToolTimeout = TimeSpan.FromMilliseconds(20)
            });

        var result = loop.Run("run a slow tool");

        Assert.Equal("TimedOut", result.State);
        var timeout = Assert.Single(result.TraceEvents.Where(trace => trace.Kind == TraceEventKind.TimedOut));
        Assert.Equal("tool_timed_out", timeout.ErrorCode);
        Assert.Equal("tool-1", timeout.ToolCallId);
    }

    [Fact]
    public void Run_UnknownToolRecordsDeniedTrace() {
        using var repo = RepoLikeTempDirectory.Create();
        var loop = new AgentLoop(
            new SingleToolCallProvider("write_file"),
            new DemoToolRegistry(repo.Root));

        var result = loop.Run("write a file");

        Assert.Equal("CompletedWithDeniedTool", result.State);
        var denied = Assert.Single(result.TraceEvents.Where(trace => trace.Kind == TraceEventKind.ToolDenied));
        Assert.Equal("tool_denied", denied.ErrorCode);
        Assert.Contains("[DENY]", denied.ToDisplayLine(), StringComparison.Ordinal);
    }

    [Fact]
    public void Run_MalformedToolArgumentsRecordsErrorTrace() {
        using var repo = RepoLikeTempDirectory.Create();
        var loop = new AgentLoop(
            new SingleToolCallProvider("read_file", arguments: new Dictionary<string, string>()),
            new DemoToolRegistry(repo.Root));

        var result = loop.Run("read a file");

        Assert.Equal("CompletedWithError", result.State);
        var error = Assert.Single(result.TraceEvents.Where(trace => trace.ErrorCode == "invalid_tool_args"));
        Assert.Equal(TraceEventKind.Error, error.Kind);
        Assert.Contains("[ERR]", error.ToDisplayLine(), StringComparison.Ordinal);
    }

    [Fact]
    public void Run_EmptyProviderResponseRecordsErrorTrace() {
        var loop = new AgentLoop(
            new EmptyProvider(),
            new SuccessfulToolRegistry());

        var result = loop.Run("do nothing");

        Assert.Equal("CompletedWithError", result.State);
        Assert.Contains(result.TraceEvents, trace => trace.ErrorCode == "empty_provider_response");
    }

    [Fact]
    public void Run_MaxToolRoundsRecordsRunLimitReached() {
        var loop = new AgentLoop(
            new SingleToolCallProvider("list_files"),
            new SuccessfulToolRegistry(),
            new AgentLoopOptions {
                MaxToolRounds = 2
            });

        var result = loop.Run("loop forever");

        Assert.Equal("RunLimitReached", result.State);
        Assert.Contains(result.TraceEvents, trace => trace.ErrorCode == "run_limit_reached");
    }

    private sealed class BlockingProvider : IModelProvider {
        public string Name => "Blocking";

        public ModelResponse Complete(ModelRequest request, CancellationToken cancellationToken = default) {
            cancellationToken.WaitHandle.WaitOne();
            cancellationToken.ThrowIfCancellationRequested();
            return new ModelResponse("unreachable", FinalMessage: "unreachable");
        }
    }

    private sealed class EmptyProvider : IModelProvider {
        public string Name => "Empty";

        public ModelResponse Complete(ModelRequest request, CancellationToken cancellationToken = default) {
            return new ModelResponse("empty");
        }
    }

    private sealed class SingleToolCallProvider : IModelProvider {
        private readonly string _toolName;
        private readonly IReadOnlyDictionary<string, string> _arguments;

        public SingleToolCallProvider(
            string toolName,
            IReadOnlyDictionary<string, string>? arguments = null) {
            _toolName = toolName;
            _arguments = arguments ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) {
                ["path"] = "."
            };
        }

        public string Name => "SingleTool";

        public ModelResponse Complete(ModelRequest request, CancellationToken cancellationToken = default) {
            return new ModelResponse(
                "tool call",
                ToolCall: new ToolCall("tool-1", _toolName, _arguments, $"{_toolName}(path: .)"));
        }
    }

    private sealed class SuccessfulToolRegistry : IToolRegistry {
        public IReadOnlyList<ToolDefinition> ListTools() =>
        [
            new("list_files", "List files.")
        ];

        public ToolResult Execute(ToolCall call, CancellationToken cancellationToken = default) {
            cancellationToken.ThrowIfCancellationRequested();
            return new ToolResult(call.Id, call.Name, true, "Tool succeeded", "ok");
        }
    }

    private sealed class BlockingToolRegistry : IToolRegistry {
        public IReadOnlyList<ToolDefinition> ListTools() =>
        [
            new("slow_tool", "Waits until cancelled.")
        ];

        public ToolResult Execute(ToolCall call, CancellationToken cancellationToken = default) {
            cancellationToken.WaitHandle.WaitOne();
            cancellationToken.ThrowIfCancellationRequested();
            return new ToolResult(call.Id, call.Name, true, "unreachable");
        }
    }

    private sealed class RepoLikeTempDirectory : IDisposable {
        private RepoLikeTempDirectory(string root) {
            Root = root;
        }

        public string Root { get; }

        public static RepoLikeTempDirectory Create() {
            var tempDir = Path.Combine(Path.GetTempPath(), $"CodingAgentTuiAgentLoopTests-{Guid.NewGuid()}");
            Directory.CreateDirectory(tempDir);
            Directory.CreateDirectory(Path.Combine(tempDir, "CodingAgentTui"));
            Directory.CreateDirectory(Path.Combine(tempDir, "CodingAgentTui.Tests"));
            File.WriteAllText(Path.Combine(tempDir, "CodingAgentTui", "README.md"), "# Trace Workbench\n\nAgent loop demo.");
            File.WriteAllText(Path.Combine(tempDir, "MissYou.slnx"), "<Solution />");
            File.WriteAllText(Path.Combine(tempDir, "agents.md"), "# agents");
            File.WriteAllText(Path.Combine(tempDir, "CLAUDE.md"), "# Claude");

            return new RepoLikeTempDirectory(tempDir);
        }

        public void Dispose() {
            try {
                Directory.Delete(Root, recursive: true);
            }
            catch (IOException) {
            }
            catch (UnauthorizedAccessException) {
            }
        }
    }
}
