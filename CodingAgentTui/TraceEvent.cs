namespace CodingAgentTui;

public enum TraceEventKind {
    UserMessage,
    ProviderRequest,
    ToolCallRequested,
    ToolStarted,
    ToolResult,
    AssistantMessage,
    ToolDenied,
    TimedOut,
    Cancelled,
    Error
}

public sealed record TraceEvent(
    string RunId,
    int Step,
    string EventId,
    TraceEventKind Kind,
    string Summary,
    string? Details = null,
    string? ToolCallId = null,
    string? CorrelationId = null,
    TimeSpan? Duration = null,
    string? ErrorCode = null,
    DateTimeOffset? Timestamp = null) {
    public string Prefix => Kind switch {
        TraceEventKind.UserMessage => "[USER]",
        TraceEventKind.ProviderRequest => "[REQ]",
        TraceEventKind.ToolCallRequested => "[TOOL]",
        TraceEventKind.ToolStarted => "[TOOL]",
        TraceEventKind.ToolResult => "[DONE]",
        TraceEventKind.AssistantMessage => "[DONE]",
        TraceEventKind.ToolDenied => "[DENY]",
        TraceEventKind.TimedOut => "[TIMEOUT]",
        TraceEventKind.Cancelled => "[CANCEL]",
        TraceEventKind.Error => "[ERR]",
        _ => "[TRACE]"
    };

    public string ToDisplayLine() {
        var durationText = Duration is { } duration
            ? $" ({duration.TotalMilliseconds:0} ms)"
            : string.Empty;

        return $"{Step:00} {Prefix} {Summary}{durationText}";
    }
}
