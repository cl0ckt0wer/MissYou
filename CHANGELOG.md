# Changelog

All notable changes to this project will be documented in this file.

## [0.1.0.0] - 2026-06-08

### Added

- Added a deterministic fake-provider agent loop that records user messages, provider requests, tool calls, tool results, and final answers as trace events.
- Added repository-bound demo model tools for listing files, reading files, and searching text while excluding generated and local runtime folders.
- Added trace timeline controls with `/trace latest`, `/trace all`, and `/trace <run-id>`.
- Added JSON-lines session logging under `.missyou/logs/` with `/log` for the active log path.
- Added unit coverage for the agent loop, trace state, tool registry behavior, and session logging.

### Changed

- Updated the terminal UI to show agent status, trace history, and output together in the right pane.
- Updated the project README with the fake-provider trace workflow, session log behavior, and new commands.

### Fixed

- Resolved the default repository root from nested project directories so the documented project-local run command still gives model tools access to the repo.
- Ignored local `.missyou/` runtime logs in git.
