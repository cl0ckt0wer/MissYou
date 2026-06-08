using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;

namespace CodingAgentTui;

public interface ICommandRunner {
    string Run(string command);
}

public sealed class PowerShellCommandRunner : ICommandRunner {
    public string Run(string command) {
        var startInfo = new ProcessStartInfo {
            FileName = "pwsh",
            Arguments = $"-NoProfile -NonInteractive -Command \"{command}\"",
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        using var process = new Process { StartInfo = startInfo };
        process.Start();

        var stdout = process.StandardOutput.ReadToEnd();
        var stderr = process.StandardError.ReadToEnd();
        process.WaitForExit();

        var output = new StringBuilder();
        if (!string.IsNullOrWhiteSpace(stdout)) {
            output.AppendLine("stdout:");
            output.AppendLine(stdout.TrimEnd());
        }

        if (!string.IsNullOrWhiteSpace(stderr)) {
            output.AppendLine("stderr:");
            output.AppendLine(stderr.TrimEnd());
        }

        output.AppendLine($"exit: {process.ExitCode}");
        return output.ToString().TrimEnd();
    }
}

public sealed class CommandProcessor {
    private readonly AgentState _state;
    private readonly ICommandRunner _commandRunner;
    private readonly IAgentLoop _agentLoop;
    private readonly IAppLogger _logger;

    public CommandProcessor(AgentState state, ICommandRunner commandRunner)
        : this(state, commandRunner, AgentLoop.CreateDefault(), NullAppLogger.Instance) {
    }

    public CommandProcessor(AgentState state, ICommandRunner commandRunner, IAppLogger logger)
        : this(state, commandRunner, AgentLoop.CreateDefault(), logger) {
    }

    public CommandProcessor(AgentState state, ICommandRunner commandRunner, IAgentLoop agentLoop)
        : this(state, commandRunner, agentLoop, NullAppLogger.Instance) {
    }

    public CommandProcessor(
        AgentState state,
        ICommandRunner commandRunner,
        IAgentLoop agentLoop,
        IAppLogger logger) {
        _state = state;
        _commandRunner = commandRunner;
        _agentLoop = agentLoop;
        _logger = logger;
    }

    public void ProcessInput(string raw) {
        var command = raw.Trim();
        _logger.Info(
            "command",
            "input received",
            new Dictionary<string, string?> {
                ["kind"] = GetCommandKind(command),
                ["input"] = command
            });

        if (command.Equals("/help", StringComparison.OrdinalIgnoreCase)) {
            _state.ClearOutput();
            _state.AppendOutput("Available commands:");
            _state.AppendOutput("/run <command>   Run shell command in current repository.");
            _state.AppendOutput("/ls [path]       List files in a path.");
            _state.AppendOutput("/cat <path>      Show file contents from workspace.");
            _state.AppendOutput("/log             Show current session log path.");
            _state.AppendOutput("/trace [latest|all|<run-id>]  Switch trace timeline view.");
            _state.AppendOutput("/clear           Clear both panes.");
            _state.AppendOutput("anything else    Routed to the fake-provider agent trace loop.");
            _logger.Info("command", "help displayed");
            return;
        }

        if (command.Equals("/log", StringComparison.OrdinalIgnoreCase)) {
            var message = _logger.LogPath is null
                ? "Session logging is disabled."
                : $"Session log: {_logger.LogPath}";
            _state.AppendOutput(message);
            _logger.Info("command", "log path displayed");
            return;
        }

        if (command.Equals("/clear", StringComparison.OrdinalIgnoreCase)) {
            _state.Clear();
            _logger.Info("command", "state cleared");
            return;
        }

        if (command.Equals("/run", StringComparison.OrdinalIgnoreCase) ||
            command.StartsWith("/run ", StringComparison.OrdinalIgnoreCase)) {
            var commandBody = command.Length > "/run".Length
                ? command["/run".Length..].Trim()
                : string.Empty;

            if (string.IsNullOrWhiteSpace(commandBody)) {
                _state.AppendOutput("No command provided. Example: /run dotnet --version");
                _logger.Info("command", "shell command rejected", new Dictionary<string, string?> {
                    ["reason"] = "missing command"
                });
                return;
            }

            _state.AppendOutput($"Running: {commandBody}");
            _logger.Info("command", "shell command started", new Dictionary<string, string?> {
                ["command"] = commandBody
            });
            try {
                var commandResult = _commandRunner.Run(commandBody);
                _state.AppendOutputBlock(commandResult);
                _logger.Info("command", "shell command completed", new Dictionary<string, string?> {
                    ["command"] = commandBody,
                    ["outputLength"] = commandResult.Length.ToString()
                });
            }
            catch (Exception ex) {
                _state.AppendOutput($"Command failed: {ex.Message}");
                _logger.Error(
                    "command",
                    "shell command failed",
                    ex,
                    new Dictionary<string, string?> {
                        ["command"] = commandBody
                    });
            }

            return;
        }

        if (command.Equals("/trace", StringComparison.OrdinalIgnoreCase) ||
            command.StartsWith("/trace ", StringComparison.OrdinalIgnoreCase)) {
            var traceTarget = command.Length > "/trace".Length
                ? command["/trace".Length..].Trim()
                : "latest";

            if (traceTarget.Equals("all", StringComparison.OrdinalIgnoreCase)) {
                if (_state.SelectAllTraceRuns()) {
                    _state.AppendOutput($"Trace view: {_state.TraceViewDescription}.");
                    _logger.Info("trace", "trace view changed", new Dictionary<string, string?> {
                        ["target"] = traceTarget,
                        ["description"] = _state.TraceViewDescription
                    });
                }
                else {
                    _state.AppendOutput("No trace runs yet.");
                    _logger.Info("trace", "trace view change rejected", new Dictionary<string, string?> {
                        ["target"] = traceTarget,
                        ["reason"] = "no trace runs"
                    });
                }

                return;
            }

            if (traceTarget.Equals("latest", StringComparison.OrdinalIgnoreCase)) {
                if (_state.SelectLatestTraceRun()) {
                    _state.AppendOutput($"Trace view: {_state.TraceViewDescription}.");
                    _logger.Info("trace", "trace view changed", new Dictionary<string, string?> {
                        ["target"] = traceTarget,
                        ["description"] = _state.TraceViewDescription
                    });
                }
                else {
                    _state.AppendOutput("No trace runs yet.");
                    _logger.Info("trace", "trace view change rejected", new Dictionary<string, string?> {
                        ["target"] = traceTarget,
                        ["reason"] = "no trace runs"
                    });
                }

                return;
            }

            if (_state.SelectTraceRun(traceTarget)) {
                _state.AppendOutput($"Trace view: {_state.TraceViewDescription}.");
                _logger.Info("trace", "trace view changed", new Dictionary<string, string?> {
                    ["target"] = traceTarget,
                    ["description"] = _state.TraceViewDescription
                });
            }
            else {
                _state.AppendOutput($"Trace run not found: {traceTarget}");
                _logger.Info("trace", "trace view change rejected", new Dictionary<string, string?> {
                    ["target"] = traceTarget,
                    ["reason"] = "run not found"
                });
            }

            return;
        }

        if (command.StartsWith("/ls", StringComparison.OrdinalIgnoreCase)) {
            var path = command.Length > 3 ? command[3..].Trim() : ".";
            try {
                var fullPath = Path.GetFullPath(path);
                if (!Directory.Exists(fullPath)) {
                    _state.AppendOutput($"Directory not found: {path}");
                    _logger.Info("command", "directory listing failed", new Dictionary<string, string?> {
                        ["path"] = path,
                        ["reason"] = "directory not found"
                    });
                    return;
                }

                var entries = Directory
                    .EnumerateFileSystemEntries(fullPath, "*", SearchOption.TopDirectoryOnly)
                    .Select(Path.GetFileName)
                    .ToList();

                _state.AppendOutput($"Listing: {fullPath}");
                if (entries.Count == 0) {
                    _state.AppendOutput("  (empty)");
                    _logger.Info("command", "directory listed", new Dictionary<string, string?> {
                        ["path"] = fullPath,
                        ["entryCount"] = "0"
                    });
                    return;
                }

                foreach (var entry in entries) {
                    _state.AppendOutput($"  {entry}");
                }

                _logger.Info("command", "directory listed", new Dictionary<string, string?> {
                    ["path"] = fullPath,
                    ["entryCount"] = entries.Count.ToString()
                });
            }
            catch (Exception ex) {
                _state.AppendOutput($"Failed listing directory: {ex.Message}");
                _logger.Error(
                    "command",
                    "directory listing failed",
                    ex,
                    new Dictionary<string, string?> {
                        ["path"] = path
                    });
            }

            return;
        }

        if (command.StartsWith("/cat ", StringComparison.OrdinalIgnoreCase)) {
            var path = command["/cat ".Length..].Trim();
            if (string.IsNullOrWhiteSpace(path)) {
                _state.AppendOutput("No path provided. Example: /cat Program.cs");
                _logger.Info("command", "file read rejected", new Dictionary<string, string?> {
                    ["reason"] = "missing path"
                });
                return;
            }

            var fullPath = Path.GetFullPath(path);
            if (!File.Exists(fullPath)) {
                _state.AppendOutput($"File not found: {path}");
                _logger.Info("command", "file read failed", new Dictionary<string, string?> {
                    ["path"] = path,
                    ["reason"] = "file not found"
                });
                return;
            }

            try {
                var lines = File.ReadLines(fullPath).ToList();
                _state.AppendOutput($"--- {fullPath} ---");
                for (var i = 0; i < lines.Count; i++) {
                    _state.AppendOutput($"{i + 1,4}: {lines[i]}");
                }

                _logger.Info("command", "file read", new Dictionary<string, string?> {
                    ["path"] = fullPath,
                    ["lineCount"] = lines.Count.ToString()
                });
            }
            catch (Exception ex) {
                _state.AppendOutput($"Failed reading file: {ex.Message}");
                _logger.Error(
                    "command",
                    "file read failed",
                    ex,
                    new Dictionary<string, string?> {
                        ["path"] = path
                    });
            }

            return;
        }

        _state.AppendOutput("Routing to fake-provider agent loop...");
        _logger.Info("agent", "run started", new Dictionary<string, string?> {
            ["message"] = command
        });
        try {
            var agentResult = _agentLoop.Run(command);
            foreach (var traceEvent in agentResult.TraceEvents) {
                _state.AppendTrace(traceEvent);
            }

            LogTraceEvents(agentResult);
            _state.SetAgentStatus(agentResult.ProviderName, agentResult.EnabledToolCount, agentResult.State);
            _state.AppendConversation($"[{DateTime.Now:HH:mm:ss}] agent: {agentResult.FinalMessage}");
            _state.AppendOutput(agentResult.FinalMessage);
            _logger.Info("agent", "run completed", new Dictionary<string, string?> {
                ["runId"] = agentResult.RunId,
                ["provider"] = agentResult.ProviderName,
                ["state"] = agentResult.State,
                ["finalMessage"] = agentResult.FinalMessage,
                ["traceEventCount"] = agentResult.TraceEvents.Count.ToString()
            });
        }
        catch (Exception ex) {
            var runId = "error-" + Guid.NewGuid().ToString("N")[..8];
            var failureMessage = $"Agent run failed: {ex.Message}";

            _state.AppendConversation($"[{DateTime.Now:HH:mm:ss}] agent: {ex.Message}");
            _state.AppendOutput(failureMessage);
            _state.AppendTrace(new TraceEvent(
                runId,
                1,
                $"{runId}-01",
                TraceEventKind.Error,
                "Agent loop threw an exception",
                ex.Message,
                Duration: null,
                ErrorCode: "agent_loop_failed"));
            _state.SetAgentStatus("Agent", 0, "CompletedWithError");

            _logger.Error("agent", "run failed", ex, new Dictionary<string, string?> {
                ["runId"] = runId,
                ["command"] = command
            });
            _logger.Info("trace", "event recorded", new Dictionary<string, string?> {
                ["runId"] = runId,
                ["eventId"] = $"{runId}-01",
                ["step"] = "1",
                ["kind"] = TraceEventKind.Error.ToString(),
                ["summary"] = "Agent loop threw an exception",
                ["details"] = TrimForLog(ex.Message),
                ["errorCode"] = "agent_loop_failed"
            });
        }
    }

    private void LogTraceEvents(AgentRunResult agentResult) {
        foreach (var traceEvent in agentResult.TraceEvents) {
            _logger.Info("trace", "event recorded", new Dictionary<string, string?> {
                ["runId"] = traceEvent.RunId,
                ["eventId"] = traceEvent.EventId,
                ["step"] = traceEvent.Step.ToString(),
                ["kind"] = traceEvent.Kind.ToString(),
                ["summary"] = TrimForLog(traceEvent.Summary),
                ["details"] = TrimForLog(traceEvent.Details),
                ["toolCallId"] = traceEvent.ToolCallId,
                ["correlationId"] = traceEvent.CorrelationId,
                ["durationMs"] = traceEvent.Duration?.TotalMilliseconds.ToString("0"),
                ["errorCode"] = traceEvent.ErrorCode
            });
        }
    }

    private static string GetCommandKind(string command) {
        if (command.StartsWith("/run", StringComparison.OrdinalIgnoreCase)) {
            return "shell";
        }

        if (command.StartsWith("/ls", StringComparison.OrdinalIgnoreCase)) {
            return "list";
        }

        if (command.StartsWith("/cat", StringComparison.OrdinalIgnoreCase)) {
            return "read";
        }

        if (command.StartsWith("/trace", StringComparison.OrdinalIgnoreCase)) {
            return "trace";
        }

        if (command.StartsWith("/", StringComparison.Ordinal)) {
            return "ui";
        }

        return "agent";
    }

    private static string? TrimForLog(string? value) {
        const int maxLogValueLength = 1_000;
        if (value is null || value.Length <= maxLogValueLength) {
            return value;
        }

        return value[..maxLogValueLength] + "\n[TRUNCATED]";
    }
}
