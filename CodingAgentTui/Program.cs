using System;
using System.IO;
using System.Linq;
using System.Text;
using Spectre.Console;
using Spectre.Console.Rendering;

namespace CodingAgentTui;

internal static class Program {
    private static void Main() {
        var logger = CreateSessionLogger(out var logStartupMessage);
        var state = new AgentState();
        var processor = new CommandProcessor(state, new PowerShellCommandRunner(), logger);
        state.AppendConversation("Ready. Type /help for commands or ask a coding task.");
        state.AppendOutput("Output and notes appear here.");
        state.AppendOutput(logStartupMessage);
        logger.Info("session", "started");

        try {
            while (true) {
                Render(state);

                var input = ReadInput();
                if (input is null) {
                    break;
                }

                if (string.IsNullOrWhiteSpace(input)) {
                    continue;
                }

                if (string.Equals(input, "/exit", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(input, "/quit", StringComparison.OrdinalIgnoreCase)) {
                    logger.Info("session", "exit requested");
                    break;
                }

                state.AppendConversation($"[{DateTime.Now:HH:mm:ss}] > {input}");
                processor.ProcessInput(input);
            }
        }
        finally {
            logger.Info("session", "stopped");
            if (logger is IDisposable disposableLogger) {
                disposableLogger.Dispose();
            }
        }

        ClearConsole();
        AnsiConsole.MarkupLine("[grey]Shutting down.[/]");
    }

    private static void Render(AgentState state) {
        ClearConsole();

        AnsiConsole.Write(
            new FigletText("MissYou")
                .Centered()
                .Color(Color.Cyan1));

        var table = new Table()
            .Border(TableBorder.Rounded)
            .Expand()
            .AddColumn("Conversation")
            .AddColumn("Trace / Agent Output");

        table.AddRow(
            BuildPanel("Conversation", BuildLog(state.Conversation, "No conversation yet.")),
            BuildPanel("Trace / Agent Output", BuildTraceAndOutput(state))
        );

        AnsiConsole.Write(table);
        AnsiConsole.WriteLine();
        AnsiConsole.Write(
            new Rule("[grey]Commands: /help, /log, /trace, /run <command>, /ls [[path]], /cat <path>, /clear, /exit[/]")
        );
    }

    private static IAppLogger CreateSessionLogger(out string startupMessage) {
        try {
            var logger = FileAppLogger.CreateDefault();
            startupMessage = $"Session log: {logger.LogPath}";
            return logger;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
            startupMessage = $"Session logging disabled: {ex.Message}";
            return NullAppLogger.Instance;
        }
    }

    private static IRenderable BuildPanel(string title, string text) {
        return new Panel(new Text(text)) {
            Header = new PanelHeader(title),
            Expand = true
        };
    }

    private static string? ReadInput() {
        if (Console.IsInputRedirected) {
            Console.Write("agent> ");
            return Console.ReadLine();
        }

        return AnsiConsole.Prompt(
            new TextPrompt<string>("[green]agent>[/]")
                .PromptStyle("grey")
                .AllowEmpty());
    }

    private static string BuildLog(List<string> lines, string emptyText) {
        if (lines.Count == 0) {
            return emptyText;
        }

        var buffer = new StringBuilder();
        foreach (var line in lines.TakeLast(180)) {
            buffer.AppendLine(line);
        }

        if (buffer.Length == 0) {
            return emptyText;
        }

        return buffer.ToString().TrimEnd();
    }

    private static void ClearConsole() {
        try {
            AnsiConsole.Clear();
        }
        catch (IOException) {
            // Non-interactive hosts may not expose a console buffer to clear.
        }
    }

    private static string BuildTraceAndOutput(AgentState state) {
        var buffer = new StringBuilder();
        buffer.AppendLine(state.AgentStatus);

        var visibleTraceEvents = state.GetVisibleTraceEvents();
        if (visibleTraceEvents.Count > 0) {
            buffer.AppendLine();
            buffer.AppendLine($"Trace Timeline ({state.TraceViewDescription}):");
            string? previousRunId = null;
            foreach (var traceEvent in visibleTraceEvents.TakeLast(120)) {
                if (state.ShowAllTraceRuns &&
                    !string.Equals(previousRunId, traceEvent.RunId, StringComparison.Ordinal)) {
                    buffer.AppendLine($"Run {traceEvent.RunId}:");
                    previousRunId = traceEvent.RunId;
                }

                buffer.AppendLine(traceEvent.ToDisplayLine());
                if (!string.IsNullOrWhiteSpace(traceEvent.Details)) {
                    buffer.AppendLine($"    {traceEvent.Details}");
                }
            }
        }
        else if (state.Trace.Count > 0) {
            buffer.AppendLine();
            buffer.AppendLine($"Trace Timeline ({state.TraceViewDescription}):");
            buffer.AppendLine("(no events in selected run)");
        }

        if (state.Output.Count > 0) {
            buffer.AppendLine();
            buffer.AppendLine("Agent Output:");
            foreach (var line in state.Output.TakeLast(80)) {
                buffer.AppendLine(line);
            }
        }

        return buffer.ToString().TrimEnd();
    }
}
