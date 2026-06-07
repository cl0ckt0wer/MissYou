# MissYou C# TUI Coding Agent

A starter terminal UI app for a coding agent built with **.NET 10** and **Spectre.Console**.

## Run

From the repo root (`MissYou`), run:

```bash
dotnet run --project CodingAgentTui/CodingAgentTui.csproj
```

From inside the project directory, run:

```bash
cd CodingAgentTui
dotnet run
```

## Built-in commands

- `/help` show available commands
- `/run <command>` run a shell command in the current working directory
- `/ls [path]` list files in a directory
- `/cat <path>` show file contents
- `/clear` clear both panes
- `/exit` or `/quit` to leave

Any other text is treated as a placeholder coding request and can be replaced with your model-backed agent logic.
