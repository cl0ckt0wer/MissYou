# CodingAgentTui project agent instructions

This file applies to files under `CodingAgentTui/` and overrides broader repository guidance when there is conflict.

## Project purpose and scope

- `CodingAgentTui` is a .NET 10 terminal UI app built with `Spectre.Console`.
- Focus: command handling, state transitions, and minimal terminal UX behavior.
- Keep changes in this folder small and targeted to avoid broad architecture shifts.

## Build/test commands (project-local)

- Restore and build:
  - `dotnet build CodingAgentTui/CodingAgentTui.csproj`
- Run the app:
  - `dotnet run --project CodingAgentTui/CodingAgentTui.csproj`
- Run tests for this project only (cross-project references handled by test project):
  - `dotnet test CodingAgentTui.Tests/CodingAgentTui.Tests.csproj`

## Coding conventions in this folder

- Use file-scoped namespaces.
- Prefer `internal` for types by default; use `public` only when needed across assemblies.
- Follow existing naming style:
  - `PascalCase` for types/methods/properties.
  - `camelCase` for locals/parameters.
- Use clear command constants / enums / switch patterns where command handling is expanded.
- Keep classes small and responsibility-focused (ex: parsing, execution, rendering, state should stay separate when practical).

## Console/TUI behavior expectations

- Preserve current UX semantics in existing commands:
  - `/help`, `/run`, `/ls`, `/cat`, `/clear`, `/exit`/`/quit`.
- Prefer deterministic and testable command parsing over direct side effects.
- When editing user-facing output text, keep command wording stable unless explicitly requested.
- Avoid swallowing exceptions silently; show clear user-facing errors with context.

## Testing expectations

- Any behavior change should include/adjust tests.
- Prefer adding/adjusting tests in `CodingAgentTui.Tests` that focus on one behavior per test.
- Keep tests deterministic (avoid reading ambient machine state when possible).
- For parsing changes, include:
  - valid commands
  - invalid/malformed commands
  - boundary cases (empty input, whitespace-only input, unknown command).

## File and maintenance rules

- Do not edit `bin/` or `obj/` outputs under project unless required by the task.
- If you add new files, update README notes only when command behavior changes.
- Keep edits minimal and consistent with existing style in this folder.
- If this file drifts from reality, update it immediately rather than leaving stale instructions.
