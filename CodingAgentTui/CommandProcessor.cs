using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;

namespace CodingAgentTui;

public interface ICommandRunner
{
    string Run(string command);
}

public sealed class PowerShellCommandRunner : ICommandRunner
{
    public string Run(string command)
    {
        var startInfo = new ProcessStartInfo
        {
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
        if (!string.IsNullOrWhiteSpace(stdout))
        {
            output.AppendLine("stdout:");
            output.AppendLine(stdout.TrimEnd());
        }

        if (!string.IsNullOrWhiteSpace(stderr))
        {
            output.AppendLine("stderr:");
            output.AppendLine(stderr.TrimEnd());
        }

        output.AppendLine($"exit: {process.ExitCode}");
        return output.ToString().TrimEnd();
    }
}

public sealed class CommandProcessor
{
    private readonly AgentState _state;
    private readonly ICommandRunner _commandRunner;

    public CommandProcessor(AgentState state, ICommandRunner commandRunner)
    {
        _state = state;
        _commandRunner = commandRunner;
    }

    public void ProcessInput(string raw)
    {
        var command = raw.Trim();

        if (command.Equals("/help", StringComparison.OrdinalIgnoreCase))
        {
            _state.ClearOutput();
            _state.AppendOutput("Available commands:");
            _state.AppendOutput("/run <command>   Run shell command in current repository.");
            _state.AppendOutput("/ls [path]       List files in a path.");
            _state.AppendOutput("/cat <path>      Show file contents from workspace.");
            _state.AppendOutput("/clear           Clear both panes.");
            _state.AppendOutput("anything else    Routed to the coding agent stub.");
            return;
        }

        if (command.Equals("/clear", StringComparison.OrdinalIgnoreCase))
        {
            _state.Clear();
            return;
        }

        if (command.Equals("/run", StringComparison.OrdinalIgnoreCase) ||
            command.StartsWith("/run ", StringComparison.OrdinalIgnoreCase))
        {
            var commandBody = command.Length > "/run".Length
                ? command["/run".Length..].Trim()
                : string.Empty;

            if (string.IsNullOrWhiteSpace(commandBody))
            {
                _state.AppendOutput("No command provided. Example: /run dotnet --version");
                return;
            }

            _state.AppendOutput($"Running: {commandBody}");
            try
            {
                var result = _commandRunner.Run(commandBody);
                _state.AppendOutputBlock(result);
            }
            catch (Exception ex)
            {
                _state.AppendOutput($"Command failed: {ex.Message}");
            }

            return;
        }

        if (command.StartsWith("/ls", StringComparison.OrdinalIgnoreCase))
        {
            var path = command.Length > 3 ? command[3..].Trim() : ".";
            try
            {
                var fullPath = Path.GetFullPath(path);
                if (!Directory.Exists(fullPath))
                {
                    _state.AppendOutput($"Directory not found: {path}");
                    return;
                }

                var entries = Directory
                    .EnumerateFileSystemEntries(fullPath, "*", SearchOption.TopDirectoryOnly)
                    .Select(Path.GetFileName)
                    .ToList();

                _state.AppendOutput($"Listing: {fullPath}");
                if (entries.Count == 0)
                {
                    _state.AppendOutput("  (empty)");
                    return;
                }

                foreach (var entry in entries)
                {
                    _state.AppendOutput($"  {entry}");
                }
            }
            catch (Exception ex)
            {
                _state.AppendOutput($"Failed listing directory: {ex.Message}");
            }

            return;
        }

        if (command.StartsWith("/cat ", StringComparison.OrdinalIgnoreCase))
        {
            var path = command["/cat ".Length..].Trim();
            if (string.IsNullOrWhiteSpace(path))
            {
                _state.AppendOutput("No path provided. Example: /cat Program.cs");
                return;
            }

            var fullPath = Path.GetFullPath(path);
            if (!File.Exists(fullPath))
            {
                _state.AppendOutput($"File not found: {path}");
                return;
            }

            try
            {
                var lines = File.ReadLines(fullPath).ToList();
                _state.AppendOutput($"--- {fullPath} ---");
                for (var i = 0; i < lines.Count; i++)
                {
                    _state.AppendOutput($"{i + 1,4}: {lines[i]}");
                }
            }
            catch (Exception ex)
            {
                _state.AppendOutput($"Failed reading file: {ex.Message}");
            }

            return;
        }

        _state.AppendOutput("Routing to code agent...");
        _state.AppendOutput($"Received request: {command}");
        _state.AppendOutput("No external model is connected yet. Add your coding model integration here.");
    }
}
