# MissYou Agents File

This file helps AI coding agents and collaborators work consistently in this repository.
It is intended for agent-specific context and complements the human-facing `CodingAgentTui/README.md`.

## How to create and maintain this file (best practice)

- Keep a single `agents.md` (or `AGENTS.md`) at the repository root when possible.
- Use plain Markdown only; no required schema.
- Include sections that matter for day-to-day agent work: project purpose, commands, conventions, and tests.
- Keep it concise and practical; update it when structure, tooling, or workflows change.
- For subdirectories with different rules, add nested `agents.md` files. The nearest file should take precedence for files in that subtree.
- If instructions conflict, the closest `agents.md` to the edited file should win, and direct user instructions always override this file.

## Repository overview

- .NET 10 solution with a terminal UI app and a companion test project.
- Primary goal: provide a starter TUI coding agent with command parsing and state handling.

### Directory summary

- `CodingAgentTui/`
  - Main executable project
  - Source: `Program.cs`, `CommandProcessor.cs`, `AgentState.cs`
  - Project file: `CodingAgentTui.csproj`
  - Project doc: `README.md`
- `CodingAgentTui.Tests/`
  - Unit tests for the app project
  - Source: `CommandProcessorTests.cs`, `AgentStateTests.cs`
  - Project file: `CodingAgentTui.Tests.csproj`
- `MissYou.slnx`
  - Solution file that references both projects
- `bin/` and `obj/` (and subfolders)
  - Build artifacts; avoid editing/committing generated files unless required by tooling.

## Build and validation commands

- Restore + build:
  - `dotnet build MissYou.slnx`
- Run app:
  - `dotnet run --project CodingAgentTui/CodingAgentTui.csproj`
- Run tests:
  - `dotnet test CodingAgentTui.Tests/CodingAgentTui.Tests.csproj`
- Optional formatting/analyzers:
  - `dotnet format`
  - Keep style checks green before finishing changes where feasible.

## gstack workflow

- This repo is gstack-enabled for AI-assisted workflows.
- When gstack skills are available, use the matching skill for substantial workflow tasks:
  `/review` for pre-landing review, `/investigate` for debugging, `/qa` or `/qa-only` for browser QA,
  `/ship` for release flow, and planning skills such as `/office-hours`, `/autoplan`, or `/plan-eng-review`
  before broad feature work.
- For OpenAI Codex CLI, install or update gstack with:
  `git clone --single-branch --depth 1 https://github.com/garrytan/gstack.git ~/.gstack/repos/gstack`
  then `cd ~/.gstack/repos/gstack && ./setup --host codex --team`.
- For Claude Code, `CLAUDE.md` and `.claude/hooks/check-gstack.sh` require a global gstack install at
  `~/.claude/skills/gstack`.

## .NET best practices for this repo

General guidance below follows Microsoft .NET/C# documentation and should be applied when touched.

### Project and solution hygiene

- Start with focused, small projects.
- Keep a project’s responsibility clear and avoid unnecessary split into extra projects.
- Prefer dependency sharing via explicit project references (already used by `CodingAgentTui.Tests`).

### Namespace and organization

- Match namespaces to folder structure where practical.
- Keep namespaces organized by feature area (for example, `MissYou.CodingAgentTui.Commands`) rather than by type kind.
- Prefer file-scoped namespaces in new files.
- Favor `internal` by default for types that do not need to be public across assemblies.

### C# conventions

- Use clear, idiomatic naming:
  - `PascalCase`: types, methods, properties, public members
  - `camelCase`: local variables and parameters
- Prefer modern language features and avoid outdated constructs when introducing new code.
- Use specific exception types where possible; avoid broad catch patterns without rethrow strategy.
- Prefer readability:
  - keep methods small and focused
  - prefer early returns and clear naming over dense logic
  - avoid unnecessary abstractions
- For strings, prefer interpolation for readable composition.

### Nullability and correctness

- `Nullable` is enabled for both projects; keep nullability intent explicit.
- Validate input at boundaries (CLI args, command text, file paths) before deeper processing.
- Handle async operations and I/O thoughtfully; avoid fire-and-forget patterns for command execution.

### Testing expectations

- When changing behavior, add or update unit tests in `CodingAgentTui.Tests`.
- Prefer deterministic tests and avoid assumptions tied to current working directory or machine state.
- Keep tests focused: one scenario per test case, clear assertions, explicit intent.

## Commands and editing etiquette for agents

- Read top-down: start with `README.md` then `agents.md`, then affected source files.
- Avoid large behavioral refactors unless required by the task.
- Preserve existing coding style and naming used in adjacent files unless a broader style update is requested.
- Do not edit generated artifacts in `bin/` and `obj/` unless the task explicitly targets build output handling.
- If you spot a rule violation, propose the smallest safe fix and keep edits minimal.

## Tooling preference note (Windows)

- Prefer PowerShell (`pwsh`) workflows for JSON and scripting tasks on Windows.
- Avoid introducing or recommending `jq` in this repository as a required dependency; use PowerShell equivalents instead.

## Notes

- If this file is split later for submodules or features, keep this root file as the source of global conventions and put detailed local instructions in nested files.
