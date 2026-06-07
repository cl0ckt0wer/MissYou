using System;
using System.Linq;
using System.Text;
using Spectre.Console;
using Spectre.Console.Rendering;

namespace CodingAgentTui;

internal static class Program
{
    private static void Main()
    {
        var state = new AgentState();
        var processor = new CommandProcessor(state, new PowerShellCommandRunner());
        state.AppendConversation("Ready. Type /help for commands or ask a coding task.");
        state.AppendOutput("Output and notes appear here.");

        while (true)
        {
            Render(state);

            var input = AnsiConsole.Prompt(
                new TextPrompt<string>("[green]agent>[/]")
                    .PromptStyle("grey")
                    .AllowEmpty());

            if (string.IsNullOrWhiteSpace(input))
            {
                continue;
            }

            if (string.Equals(input, "/exit", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(input, "/quit", StringComparison.OrdinalIgnoreCase))
            {
                break;
            }

            state.AppendConversation($"[{DateTime.Now:HH:mm:ss}] > {input}");
            processor.ProcessInput(input);
        }

        AnsiConsole.Clear();
        AnsiConsole.MarkupLine("[grey]Shutting down.[/]");
    }

    private static void Render(AgentState state)
    {
        AnsiConsole.Clear();

        AnsiConsole.Write(
            new FigletText("MissYou")
                .Centered()
                .Color(Color.Cyan1));

        var table = new Table()
            .Border(TableBorder.Rounded)
            .Expand()
            .AddColumn("Conversation")
            .AddColumn("Agent Output");

        table.AddRow(
            BuildPanel("Conversation", BuildLog(state.Conversation, "No conversation yet.")),
            BuildPanel("Agent Output", BuildLog(state.Output, "No output yet."))
        );

        AnsiConsole.Write(table);
        AnsiConsole.WriteLine();
        AnsiConsole.Write(
            new Rule("[grey]Commands: /help, /run <command>, /ls [path], /cat <path>, /clear, /exit[/]")
        );
    }

    private static IRenderable BuildPanel(string title, string text)
    {
        return new Panel(new Text(text))
        {
            Header = new PanelHeader(title),
            Expand = true
        };
    }

    private static string BuildLog(List<string> lines, string emptyText)
    {
        if (lines.Count == 0)
        {
            return emptyText;
        }

        var buffer = new StringBuilder();
        foreach (var line in lines.TakeLast(180))
        {
            buffer.AppendLine(line);
        }

        if (buffer.Length == 0)
        {
            return emptyText;
        }

        return buffer.ToString().TrimEnd();
    }
}
