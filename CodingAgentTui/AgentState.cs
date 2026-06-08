namespace CodingAgentTui;

public sealed class AgentState {
    public const int MaxLogLines = 220;

    public List<string> Conversation { get; } = new();
    public List<string> Output { get; } = new();
    public List<TraceEvent> Trace { get; } = new();
    public string AgentStatus { get; private set; } = "Provider: Fake | Tools: 3 enabled | State: Idle";
    public string? SelectedTraceRunId { get; private set; }
    public bool ShowAllTraceRuns { get; private set; }

    public int TraceRunCount => Trace.Select(traceEvent => traceEvent.RunId).Distinct(StringComparer.Ordinal).Count();

    public string TraceViewDescription {
        get {
            if (ShowAllTraceRuns) {
                return TraceRunCount == 1 ? "all runs (1)" : $"all runs ({TraceRunCount})";
            }

            return SelectedTraceRunId is null
                ? "latest run"
                : $"run {SelectedTraceRunId}";
        }
    }

    public void AppendConversation(string line) => AddLine(Conversation, line);

    public void AppendOutput(string line) => AddLine(Output, line);

    public void AppendTrace(TraceEvent traceEvent) {
        AddLine(Trace, traceEvent);
        SelectedTraceRunId = traceEvent.RunId;
        ShowAllTraceRuns = false;
    }

    public void SetAgentStatus(string providerName, int enabledToolCount, string state) {
        AgentStatus = $"Provider: {providerName} | Tools: {enabledToolCount} enabled | State: {state}";
    }

    public void AppendOutputBlock(string block) {
        if (string.IsNullOrWhiteSpace(block)) {
            AppendOutput("(empty)");
            return;
        }

        foreach (var line in block.Replace("\r", string.Empty, StringComparison.Ordinal).Split('\n')) {
            AppendOutput(line);
        }
    }

    public void Clear() {
        Conversation.Clear();
        Output.Clear();
        Trace.Clear();
        SelectedTraceRunId = null;
        ShowAllTraceRuns = false;
        SetAgentStatus("Fake", 3, "Idle");
        AppendConversation("Ready. Type /help for commands or ask a coding task.");
        AppendOutput("Output and notes appear here.");
    }

    public void ClearOutput() {
        Output.Clear();
    }

    public IReadOnlyList<TraceEvent> GetVisibleTraceEvents() {
        if (ShowAllTraceRuns) {
            return Trace;
        }

        var selectedRunId = SelectedTraceRunId ?? Trace.LastOrDefault()?.RunId;
        if (selectedRunId is null) {
            return [];
        }

        return Trace
            .Where(traceEvent => string.Equals(traceEvent.RunId, selectedRunId, StringComparison.Ordinal))
            .ToList();
    }

    public bool SelectLatestTraceRun() {
        var latestRunId = Trace.LastOrDefault()?.RunId;
        if (latestRunId is null) {
            return false;
        }

        SelectedTraceRunId = latestRunId;
        ShowAllTraceRuns = false;
        return true;
    }

    public bool SelectTraceRun(string runIdOrPrefix) {
        var selectedRunId = Trace
            .Select(traceEvent => traceEvent.RunId)
            .Distinct(StringComparer.Ordinal)
            .LastOrDefault(runId => runId.StartsWith(runIdOrPrefix, StringComparison.OrdinalIgnoreCase));

        if (selectedRunId is null) {
            return false;
        }

        SelectedTraceRunId = selectedRunId;
        ShowAllTraceRuns = false;
        return true;
    }

    public bool SelectAllTraceRuns() {
        if (Trace.Count == 0) {
            return false;
        }

        ShowAllTraceRuns = true;
        SelectedTraceRunId = null;
        return true;
    }

    private static void AddLine<T>(List<T> target, T line) {
        if (target.Count >= MaxLogLines) {
            var remove = target.Count - MaxLogLines + 1;
            if (remove > 0) {
                target.RemoveRange(0, remove);
            }
        }

        target.Add(line);
    }
}
