using System.Diagnostics;

namespace CodingAgentTui;

public interface IAgentLoop {
    AgentRunResult Run(string userMessage, CancellationToken cancellationToken = default);
}

public sealed record AgentRunResult(
    string RunId,
    string FinalMessage,
    string ProviderName,
    int EnabledToolCount,
    string State,
    IReadOnlyList<TraceEvent> TraceEvents);

public sealed record AgentLoopOptions {
    public int MaxToolRounds { get; init; } = 4;
    public TimeSpan ProviderTimeout { get; init; } = TimeSpan.FromSeconds(5);
    public TimeSpan ToolTimeout { get; init; } = TimeSpan.FromSeconds(5);
}

public sealed class AgentLoop : IAgentLoop {
    private readonly IModelProvider _modelProvider;
    private readonly IToolRegistry _toolRegistry;
    private readonly AgentLoopOptions _options;

    public AgentLoop(
        IModelProvider modelProvider,
        IToolRegistry toolRegistry,
        AgentLoopOptions? options = null) {
        _modelProvider = modelProvider;
        _toolRegistry = toolRegistry;
        _options = options ?? new AgentLoopOptions();
    }

    public static AgentLoop CreateDefault(string? repositoryRoot = null) {
        var resolvedRoot = ResolveRepositoryRoot(repositoryRoot ?? Directory.GetCurrentDirectory());

        return new AgentLoop(
            new FakeModelProvider(),
            new DemoToolRegistry(resolvedRoot));
    }

    public AgentRunResult Run(string userMessage, CancellationToken cancellationToken = default) {
        var runId = Guid.NewGuid().ToString("N")[..8];
        var trace = new List<TraceEvent>();
        var step = 0;
        var tools = _toolRegistry.ListTools();
        ToolResult? previousToolResult = null;

        AddTrace(TraceEventKind.UserMessage, userMessage);

        for (var round = 1; round <= _options.MaxToolRounds; round++) {
            if (cancellationToken.IsCancellationRequested) {
                return Cancel("Run cancelled before the provider finished.");
            }

            var request = new ModelRequest(userMessage, tools, previousToolResult);
            AddTrace(
                TraceEventKind.ProviderRequest,
                previousToolResult is null
                    ? $"{_modelProvider.Name}ModelProvider receives user message"
                    : $"{_modelProvider.Name}ModelProvider receives tool result",
                details: $"tools advertised: {string.Join(", ", tools.Select(tool => tool.Name))}",
                correlationId: previousToolResult?.ToolCallId);

            ModelResponse response;
            using (var providerDeadline = CreateDeadline(_options.ProviderTimeout, cancellationToken)) {
                try {
                    response = _modelProvider.Complete(request, providerDeadline.Token);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) {
                    return Cancel("Run cancelled while waiting for the provider.");
                }
                catch (OperationCanceledException) {
                    return Timeout(
                        "Provider timed out",
                        $"Deadline: {_options.ProviderTimeout.TotalMilliseconds:0} ms.",
                        "provider_timed_out");
                }
                catch (Exception ex) {
                    AddTrace(
                        TraceEventKind.Error,
                        "Provider failed",
                        details: ex.Message,
                        errorCode: "provider_failed");
                    return Complete("The provider failed before returning a response.", "CompletedWithError");
                }
            }

            if (response.ToolCall is { } toolCall) {
                AddTrace(
                    TraceEventKind.ToolCallRequested,
                    toolCall.Summary,
                    details: FormatArguments(toolCall.Arguments),
                    toolCallId: toolCall.Id);

                AddTrace(
                    TraceEventKind.ToolStarted,
                    FormatStartedTool(toolCall),
                    toolCallId: toolCall.Id);

                var stopwatch = Stopwatch.StartNew();
                ToolResult toolResult;
                using (var toolDeadline = CreateDeadline(_options.ToolTimeout, cancellationToken)) {
                    try {
                        toolResult = _toolRegistry.Execute(toolCall, toolDeadline.Token);
                    }
                    catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) {
                        stopwatch.Stop();
                        return Cancel("Run cancelled while a tool was executing.", toolCall.Id, stopwatch.Elapsed);
                    }
                    catch (OperationCanceledException) {
                        stopwatch.Stop();
                        return Timeout(
                            "Tool timed out",
                            $"Tool: {toolCall.Name}. Deadline: {_options.ToolTimeout.TotalMilliseconds:0} ms.",
                            "tool_timed_out",
                            toolCall.Id,
                            stopwatch.Elapsed);
                    }
                    catch (Exception ex) {
                        stopwatch.Stop();
                        AddTrace(
                            TraceEventKind.Error,
                            $"Tool failed: {toolCall.Name}",
                            details: ex.Message,
                            toolCallId: toolCall.Id,
                            duration: stopwatch.Elapsed,
                            errorCode: "tool_failed");
                        return Complete($"Tool failed: {toolCall.Name}", "CompletedWithError");
                    }
                }

                stopwatch.Stop();

                var kind = toolResult.Success
                    ? TraceEventKind.ToolResult
                    : IsDenied(toolResult)
                        ? TraceEventKind.ToolDenied
                    : TraceEventKind.Error;

                AddTrace(
                    kind,
                    toolResult.Summary,
                    details: toolResult.Details,
                    toolCallId: toolResult.ToolCallId,
                    duration: stopwatch.Elapsed,
                    errorCode: toolResult.ErrorCode);

                if (!toolResult.Success) {
                    var state = kind == TraceEventKind.ToolDenied
                        ? "CompletedWithDeniedTool"
                        : "CompletedWithError";
                    return Complete(toolResult.Summary, state);
                }

                previousToolResult = toolResult;
                continue;
            }

            if (!string.IsNullOrWhiteSpace(response.FinalMessage)) {
                AddTrace(TraceEventKind.AssistantMessage, response.FinalMessage);
                return Complete(response.FinalMessage, "Completed");
            }

            AddTrace(TraceEventKind.Error, "Provider returned no final message or tool call", errorCode: "empty_provider_response");
            return Complete("The fake provider returned no work to do.", "CompletedWithError");
        }

        AddTrace(TraceEventKind.Error, "Run limit reached", errorCode: "run_limit_reached");
        return Complete("The fake provider reached the tool-call round limit.", "RunLimitReached");

        void AddTrace(
            TraceEventKind kind,
            string summary,
            string? details = null,
            string? toolCallId = null,
            string? correlationId = null,
            TimeSpan? duration = null,
            string? errorCode = null) {
            step++;
            trace.Add(new TraceEvent(
                runId,
                step,
                $"{runId}-{step:00}",
                kind,
                summary,
                details,
                toolCallId,
                correlationId,
                duration,
                errorCode,
                DateTimeOffset.UtcNow));
        }

        AgentRunResult Cancel(string finalMessage, string? toolCallId = null, TimeSpan? duration = null) {
            AddTrace(
                TraceEventKind.Cancelled,
                "Run cancelled",
                details: finalMessage,
                toolCallId: toolCallId,
                duration: duration,
                errorCode: "run_cancelled");
            return Complete(finalMessage, "Cancelled");
        }

        AgentRunResult Timeout(
            string summary,
            string details,
            string errorCode,
            string? toolCallId = null,
            TimeSpan? duration = null) {
            AddTrace(
                TraceEventKind.TimedOut,
                summary,
                details: details,
                toolCallId: toolCallId,
                duration: duration,
                errorCode: errorCode);
            return Complete(summary, "TimedOut");
        }

        AgentRunResult Complete(string finalMessage, string state) {
            return new AgentRunResult(
                runId,
                finalMessage,
                _modelProvider.Name,
                tools.Count,
                state,
                trace);
        }
    }

    private static CancellationTokenSource CreateDeadline(TimeSpan timeout, CancellationToken cancellationToken) {
        var source = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        source.CancelAfter(timeout);
        return source;
    }

    private static bool IsDenied(ToolResult toolResult) {
        return toolResult.ErrorCode is "tool_denied" or "path_rejected" or "file_too_large";
    }

    private static string FormatArguments(IReadOnlyDictionary<string, string> arguments) {
        return string.Join(", ", arguments.Select(argument => $"{argument.Key}: {argument.Value}"));
    }

    private static string GetArgument(ToolCall call, string key, string fallback) {
        return call.Arguments.TryGetValue(key, out var value) ? value : fallback;
    }

    private static string FormatStartedTool(ToolCall call) {
        return call.Name switch {
            "search_text" => $"search_text(\"{GetArgument(call, "pattern", string.Empty)}\" in \"{GetArgument(call, "path", ".")}\")",
            _ => $"{call.Name}(\"{GetArgument(call, "path", ".")}\")"
        };
    }

    private static string ResolveRepositoryRoot(string startPath) {
        var fullStartPath = Path.GetFullPath(startPath);
        var current = Directory.Exists(fullStartPath)
            ? fullStartPath
            : Path.GetDirectoryName(fullStartPath);

        while (!string.IsNullOrWhiteSpace(current) && Directory.Exists(current)) {
            if (Directory.Exists(Path.Combine(current, ".git")) || HasSolutionFile(current)) {
                return current;
            }

            current = Directory.GetParent(current)?.FullName;
        }

        return fullStartPath;
    }

    private static bool HasSolutionFile(string directory) {
        try {
            return Directory.EnumerateFiles(directory, "*.sln", SearchOption.TopDirectoryOnly).Any() ||
                Directory.EnumerateFiles(directory, "*.slnx", SearchOption.TopDirectoryOnly).Any();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
            return false;
        }
    }
}
