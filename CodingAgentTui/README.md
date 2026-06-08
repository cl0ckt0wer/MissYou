# MissYou C# Agent Trace Workbench

A starter terminal UI workbench for learning how coding agents work from the inside, built with **.NET 10** and **Spectre.Console**.

V1 uses a deterministic `FakeModelProvider` by default. The goal is to make the agent loop visible before adding a real provider: user message, provider request, advertised tools, model-selected tool call, tool result, follow-up provider request, and final answer.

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
- `/log` show the current session log path
- `/trace [latest|all|<run-id>]` switch the trace timeline view
- `/clear` clear both panes
- `/exit` or `/quit` to leave

Any other text is routed into the fake-provider agent trace loop.

## Session logs

Each app session writes local JSON-lines logs under `.missyou/logs/`. The log records command inputs, shell/list/read outcomes, agent run starts and completions, and individual trace events with run ids and step ids.

Use `/log` inside the app to show the active file. Logs are ignored by git because they may include prompt or command text.

## First trace

Run the app, then type:

```text
summarize this repo
```

The right pane should show a seven-step trace:

```text
01 [USER] summarize this repo
02 [REQ] FakeModelProvider receives user message
03 [TOOL] list_files(path: .)
04 [TOOL] list_files(".")
05 [DONE] ... top-level entries
06 [REQ] FakeModelProvider receives tool result
07 [DONE] This repo is a small .NET TUI coding-agent starter with app and test projects.
```

The fake provider also recognizes simple read and search prompts:

```text
read the README
search for AgentState
```

These route to `read_file` and `search_text` respectively, then show the same request -> tool -> result -> final-answer loop.

Each agent request creates a separate trace run. The trace pane selects the latest run automatically. Use `/trace all` to inspect every run together, `/trace latest` to return to the newest run, or `/trace <run-id>` to select an older run by id prefix.

User commands and model-callable tools intentionally use different names for now:

| User command | Model tool |
|--------------|------------|
| `/ls [path]` | `list_files(path)` |
| `/cat <path>` | `read_file(path)` |
| no direct command yet | `search_text(pattern, path)` |

The demo tools are read-only and repository-bound. They reject paths outside the repo, generated `bin/` and `obj/` folders, the local `.missyou/` runtime folder, and oversized file reads.

Real OpenAI/Azure/provider integration is deferred until the fake trace contract is stable and tested.
