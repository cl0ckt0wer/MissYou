namespace CodingAgentTui;

public interface IModelProvider {
    string Name { get; }

    ModelResponse Complete(ModelRequest request, CancellationToken cancellationToken = default);
}

public sealed record ModelRequest(
    string UserMessage,
    IReadOnlyList<ToolDefinition> Tools,
    ToolResult? PreviousToolResult = null);

public sealed record ModelResponse(
    string Summary,
    string? FinalMessage = null,
    ToolCall? ToolCall = null);

public sealed class FakeModelProvider : IModelProvider {
    public string Name => "Fake";

    public ModelResponse Complete(ModelRequest request, CancellationToken cancellationToken = default) {
        cancellationToken.ThrowIfCancellationRequested();

        if (request.PreviousToolResult is null) {
            return new ModelResponse(
                "FakeModelProvider receives user message",
                ToolCall: SelectToolCall(request.UserMessage));
        }

        return new ModelResponse(
            "FakeModelProvider receives tool result",
            BuildFinalMessage(request.PreviousToolResult));
    }

    private static ToolCall SelectToolCall(string userMessage) {
        if (IsSearchRequest(userMessage)) {
            var pattern = ExtractSearchPattern(userMessage);
            return new ToolCall(
                "tool-1",
                "search_text",
                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) {
                    ["pattern"] = pattern,
                    ["path"] = "."
                },
                $"search_text(pattern: {pattern}, path: .)");
        }

        if (IsReadRequest(userMessage)) {
            var path = ExtractReadPath(userMessage);
            return new ToolCall(
                "tool-1",
                "read_file",
                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) {
                    ["path"] = path
                },
                $"read_file(path: {path})");
        }

        return new ToolCall(
            "tool-1",
            "list_files",
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) {
                ["path"] = "."
            },
            "list_files(path: .)");
    }

    private static bool IsReadRequest(string userMessage) {
        return userMessage.Contains("read", StringComparison.OrdinalIgnoreCase) ||
            userMessage.Contains("cat ", StringComparison.OrdinalIgnoreCase) ||
            userMessage.Contains("readme", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsSearchRequest(string userMessage) {
        return userMessage.Contains("search", StringComparison.OrdinalIgnoreCase) ||
            userMessage.Contains("find", StringComparison.OrdinalIgnoreCase);
    }

    private static string ExtractReadPath(string userMessage) {
        var tokens = userMessage.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var token in tokens) {
            var normalized = TrimToken(token);
            if (normalized.Contains('/', StringComparison.Ordinal) ||
                normalized.Contains('\\', StringComparison.Ordinal) ||
                Path.HasExtension(normalized)) {
                return normalized;
            }
        }

        if (userMessage.Contains("claude", StringComparison.OrdinalIgnoreCase)) {
            return "CLAUDE.md";
        }

        return "CodingAgentTui/README.md";
    }

    private static string ExtractSearchPattern(string userMessage) {
        var lower = userMessage.ToLowerInvariant();
        var marker = lower.Contains("search for ", StringComparison.Ordinal)
            ? "search for "
            : lower.Contains("find ", StringComparison.Ordinal)
                ? "find "
                : "search ";

        var start = lower.IndexOf(marker, StringComparison.Ordinal);
        if (start < 0) {
            return "agent";
        }

        var remainder = userMessage[(start + marker.Length)..].Trim();
        var inIndex = remainder.IndexOf(" in ", StringComparison.OrdinalIgnoreCase);
        if (inIndex >= 0) {
            remainder = remainder[..inIndex].Trim();
        }

        var pattern = TrimToken(remainder);
        return string.IsNullOrWhiteSpace(pattern) ? "agent" : pattern;
    }

    private static string TrimToken(string token) {
        return token.Trim().Trim('"', '\'', '`', '.', ',', ':', ';');
    }

    private static string BuildFinalMessage(ToolResult toolResult) {
        return toolResult.ToolName.ToLowerInvariant() switch {
            "read_file" => $"I read the file. {toolResult.Summary}",
            "search_text" => $"I searched the repo. {toolResult.Summary}",
            _ => "This repo is a small .NET TUI coding-agent starter with app and test projects."
        };
    }
}
