using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Text;

namespace CodingAgentTui;

public interface IToolRegistry {
    IReadOnlyList<ToolDefinition> ListTools();

    ToolResult Execute(ToolCall call, CancellationToken cancellationToken = default);
}

public sealed record ToolDefinition(string Name, string Description);

public sealed record ToolCall(
    string Id,
    string Name,
    IReadOnlyDictionary<string, string> Arguments,
    string Summary);

public sealed record ToolResult(
    string ToolCallId,
    string ToolName,
    bool Success,
    string Summary,
    string? Details = null,
    string? ErrorCode = null);

public sealed class DemoToolRegistry : IToolRegistry {
    private const long MaxFileBytes = 64 * 1024;
    private const int MaxDetailChars = 4_000;
    private const int MaxSearchMatches = 20;

    private readonly string _repositoryRoot;

    public DemoToolRegistry(string repositoryRoot) {
        _repositoryRoot = Path.GetFullPath(repositoryRoot);
    }

    public IReadOnlyList<ToolDefinition> ListTools() =>
    [
        new("list_files", "List top-level files under the repository root."),
        new("read_file", "Read a text file under the repository root."),
        new("search_text", "Search text under the repository root.")
    ];

    public ToolResult Execute(ToolCall call, CancellationToken cancellationToken = default) {
        cancellationToken.ThrowIfCancellationRequested();

        return call.Name.ToLowerInvariant() switch {
            "list_files" => ExecuteListFiles(call, cancellationToken),
            "read_file" => ExecuteReadFile(call, cancellationToken),
            "search_text" => ExecuteSearchText(call, cancellationToken),
            _ => new ToolResult(
                call.Id,
                call.Name,
                false,
                $"Tool denied: {call.Name}",
                "Available tools: list_files, read_file, search_text.",
                "tool_denied")
        };
    }

    private ToolResult ExecuteListFiles(ToolCall call, CancellationToken cancellationToken) {
        var requestedPath = call.Arguments.TryGetValue("path", out var path)
            ? path
            : ".";

        if (!TryResolveRepositoryPath(requestedPath, out var fullPath, out var error)) {
            return new ToolResult(
                call.Id,
                call.Name,
                false,
                $"Path rejected: {requestedPath}",
                error,
                "path_rejected");
        }

        if (!Directory.Exists(fullPath)) {
            return new ToolResult(
                call.Id,
                call.Name,
                false,
                $"Directory not found: {requestedPath}",
                null,
                "directory_not_found");
        }

        var entries = new List<string>();
        foreach (var entry in Directory.EnumerateFileSystemEntries(fullPath, "*", SearchOption.TopDirectoryOnly)) {
            cancellationToken.ThrowIfCancellationRequested();
            if (ShouldHideEntry(entry)) {
                continue;
            }

            var name = Directory.Exists(entry)
                ? $"{Path.GetFileName(entry)}/"
                : Path.GetFileName(entry);

            if (!string.IsNullOrWhiteSpace(name)) {
                entries.Add(name);
            }
        }

        entries = entries
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var totalCount = entries.Count;
        var shownEntries = entries.Take(12).ToList();

        var summary = totalCount == 1
            ? "1 top-level entry"
            : totalCount == 0
                ? "0 top-level entries"
                : $"{totalCount} top-level entries"
                    + (totalCount > shownEntries.Count ? $" (showing first {shownEntries.Count})" : string.Empty);

        var details = shownEntries.Count == 0
            ? "(empty)"
            : string.Join(", ", shownEntries);

        return new ToolResult(call.Id, call.Name, true, summary, details);
    }

    private ToolResult ExecuteReadFile(ToolCall call, CancellationToken cancellationToken) {
        if (!TryGetRequiredArgument(call, "path", out var requestedPath, out var argumentError)) {
            return argumentError;
        }

        if (!TryResolveRepositoryPath(requestedPath, out var fullPath, out var error)) {
            return new ToolResult(
                call.Id,
                call.Name,
                false,
                $"Path rejected: {requestedPath}",
                error,
                "path_rejected");
        }

        if (Directory.Exists(fullPath)) {
            return new ToolResult(
                call.Id,
                call.Name,
                false,
                $"Path is a directory: {requestedPath}",
                "read_file expects a repository-relative file path.",
                "path_is_directory");
        }

        if (!File.Exists(fullPath)) {
            return new ToolResult(
                call.Id,
                call.Name,
                false,
                $"File not found: {requestedPath}",
                null,
                "file_not_found");
        }

        var fileInfo = new FileInfo(fullPath);
        if (fileInfo.Length > MaxFileBytes) {
            return new ToolResult(
                call.Id,
                call.Name,
                false,
                $"File too large: {requestedPath}",
                $"Limit: {MaxFileBytes} bytes. Actual: {fileInfo.Length} bytes.",
                "file_too_large");
        }

        try {
            cancellationToken.ThrowIfCancellationRequested();
            var content = File.ReadAllText(fullPath);
            cancellationToken.ThrowIfCancellationRequested();
            var lineCount = content.Length == 0
                ? 0
                : content.Replace("\r", string.Empty, StringComparison.Ordinal).Split('\n').Length;
            var relativePath = Path.GetRelativePath(_repositoryRoot, fullPath);
            var summary = lineCount == 1
                ? $"Read 1 line from {relativePath}"
                : $"Read {lineCount} lines from {relativePath}";

            return new ToolResult(call.Id, call.Name, true, summary, Truncate(content));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
            return new ToolResult(
                call.Id,
                call.Name,
                false,
                $"Failed reading file: {requestedPath}",
                ex.Message,
                "file_read_failed");
        }
    }

    private ToolResult ExecuteSearchText(ToolCall call, CancellationToken cancellationToken) {
        if (!TryGetRequiredArgument(call, "pattern", out var pattern, out var argumentError)) {
            return argumentError;
        }

        var requestedPath = call.Arguments.TryGetValue("path", out var path)
            ? path
            : ".";

        if (!TryResolveRepositoryPath(requestedPath, out var fullPath, out var error)) {
            return new ToolResult(
                call.Id,
                call.Name,
                false,
                $"Path rejected: {requestedPath}",
                error,
                "path_rejected");
        }

        if (!File.Exists(fullPath) && !Directory.Exists(fullPath)) {
            return new ToolResult(
                call.Id,
                call.Name,
                false,
                $"Search path not found: {requestedPath}",
                null,
                "path_not_found");
        }

        var matches = new List<string>();
        var reachedMax = false;
        foreach (var file in EnumerateSearchFiles(fullPath, cancellationToken)) {
            cancellationToken.ThrowIfCancellationRequested();
            if (matches.Count >= MaxSearchMatches) {
                reachedMax = true;
                break;
            }

            AddMatches(file, pattern, matches, cancellationToken);
            if (matches.Count >= MaxSearchMatches) {
                reachedMax = true;
                break;
            }
        }

        var truncated = reachedMax;
        var summary = matches.Count == 0
            ? $"0 matches for \"{pattern}\""
            : truncated
                ? $"at least {MaxSearchMatches} matches for \"{pattern}\""
                : $"{matches.Count} matches for \"{pattern}\"";

        var details = matches.Count == 0
            ? "(no matches)"
            : string.Join(Environment.NewLine, matches);

        if (reachedMax) {
            details += Environment.NewLine + "[TRUNCATED] Search stopped at the match limit.";
        }

        return new ToolResult(call.Id, call.Name, true, summary, Truncate(details));
    }

    private static bool TryGetRequiredArgument(
        ToolCall call,
        string argumentName,
        [NotNullWhen(true)] out string? value,
        [NotNullWhen(false)] out ToolResult? error) {
        if (call.Arguments.TryGetValue(argumentName, out value) &&
            !string.IsNullOrWhiteSpace(value)) {
            error = null;
            return true;
        }

        value = null;
        error = new ToolResult(
            call.Id,
            call.Name,
            false,
            $"Missing required argument: {argumentName}",
            null,
            "invalid_tool_args");
        return false;
    }

    private static IEnumerable<string> EnumerateSearchFiles(string fullPath, CancellationToken cancellationToken) {
        if (File.Exists(fullPath)) {
            cancellationToken.ThrowIfCancellationRequested();
            if (!ShouldSkipFile(fullPath)) {
                yield return fullPath;
            }

            yield break;
        }

        var pending = new Stack<string>();
        pending.Push(fullPath);

        while (pending.Count > 0) {
            cancellationToken.ThrowIfCancellationRequested();
            var current = pending.Pop();
            IEnumerable<string> files;
            IEnumerable<string> directories;

            try {
                files = Directory.EnumerateFiles(current, "*", SearchOption.TopDirectoryOnly);
                directories = Directory.EnumerateDirectories(current, "*", SearchOption.TopDirectoryOnly);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
                continue;
            }

            foreach (var file in files) {
                cancellationToken.ThrowIfCancellationRequested();
                if (!ShouldSkipFile(file)) {
                    yield return file;
                }
            }

            foreach (var directory in directories) {
                cancellationToken.ThrowIfCancellationRequested();
                if (!ShouldHideEntry(directory) && !IsReparsePoint(directory)) {
                    pending.Push(directory);
                }
            }
        }
    }

    private void AddMatches(string file, string pattern, List<string> matches, CancellationToken cancellationToken) {
        var fileInfo = new FileInfo(file);
        if (fileInfo.Length > MaxFileBytes) {
            return;
        }

        try {
            var lineNumber = 0;
            foreach (var line in File.ReadLines(file)) {
                cancellationToken.ThrowIfCancellationRequested();
                lineNumber++;
                if (!line.Contains(pattern, StringComparison.OrdinalIgnoreCase)) {
                    continue;
                }

                var relativePath = Path.GetRelativePath(_repositoryRoot, file);
                matches.Add($"{relativePath}:{lineNumber}: {line.Trim()}");
                if (matches.Count >= MaxSearchMatches) {
                    return;
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
        }
    }

    private static bool ShouldSkipFile(string path) {
        return ShouldHideEntry(path) || IsReparsePoint(path);
    }

    private static bool ShouldHideEntry(string path) {
        var name = Path.GetFileName(path);
        return string.Equals(name, ".git", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(name, ".missyou", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(name, "bin", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(name, "obj", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsReparsePoint(string path) {
        try {
            return (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
            return true;
        }
    }

    private bool TryResolveRepositoryPath(
        string requestedPath,
        [NotNullWhen(true)] out string? fullPath,
        [NotNullWhen(false)] out string? error) {
        fullPath = null;
        error = null;

        string resolved;
        try {
            var combined = Path.IsPathFullyQualified(requestedPath)
                ? requestedPath
                : Path.Combine(_repositoryRoot, requestedPath);

            resolved = Path.GetFullPath(combined);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException) {
            error = $"Invalid path: {ex.Message}";
            return false;
        }

        var rootWithSeparator = Path.EndsInDirectorySeparator(_repositoryRoot)
            ? _repositoryRoot
            : _repositoryRoot + Path.DirectorySeparatorChar;

        if (!string.Equals(resolved, _repositoryRoot, StringComparison.OrdinalIgnoreCase) &&
            !resolved.StartsWith(rootWithSeparator, StringComparison.OrdinalIgnoreCase)) {
            error = "Resolved path escapes the repository root.";
            return false;
        }

        if (!TryRejectEscapingLinks(resolved, out error)) {
            return false;
        }

        var relative = Path.GetRelativePath(_repositoryRoot, resolved);
        var segments = relative.Split(
            [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar],
            StringSplitOptions.RemoveEmptyEntries);

        if (segments.Any(segment =>
                string.Equals(segment, "bin", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(segment, "obj", StringComparison.OrdinalIgnoreCase))) {
            error = "Generated bin/obj paths are not model-readable in the demo tool registry.";
            return false;
        }

        fullPath = resolved;
        return true;
    }

    private bool TryRejectEscapingLinks(string resolvedPath, [NotNullWhen(false)] out string? error) {
        error = null;
        var relative = Path.GetRelativePath(_repositoryRoot, resolvedPath);
        if (relative == ".") {
            return true;
        }

        var current = _repositoryRoot;
        var segments = relative.Split(
            [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar],
            StringSplitOptions.RemoveEmptyEntries);

        foreach (var segment in segments) {
            current = Path.Combine(current, segment);
            if (!TryGetExistingFileSystemInfo(current, out var info)) {
                continue;
            }

            FileSystemInfo? target;
            try {
                target = info.ResolveLinkTarget(returnFinalTarget: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
                error = $"Could not inspect link target: {current}";
                return false;
            }

            if (target is null) {
                continue;
            }

            var targetPath = Path.GetFullPath(target.FullName);
            if (!IsUnderRepositoryRoot(targetPath)) {
                error = "Resolved link target escapes the repository root.";
                return false;
            }
        }

        return true;
    }

    private static bool TryGetExistingFileSystemInfo(
        string path,
        [NotNullWhen(true)] out FileSystemInfo? info) {
        if (Directory.Exists(path)) {
            info = new DirectoryInfo(path);
            return true;
        }

        if (File.Exists(path)) {
            info = new FileInfo(path);
            return true;
        }

        info = null;
        return false;
    }

    private bool IsUnderRepositoryRoot(string path) {
        var rootWithSeparator = Path.EndsInDirectorySeparator(_repositoryRoot)
            ? _repositoryRoot
            : _repositoryRoot + Path.DirectorySeparatorChar;

        return string.Equals(path, _repositoryRoot, StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith(rootWithSeparator, StringComparison.OrdinalIgnoreCase);
    }

    private static string Truncate(string content) {
        if (content.Length <= MaxDetailChars) {
            return content;
        }

        var builder = new StringBuilder(content[..MaxDetailChars]);
        builder.AppendLine();
        builder.Append("[TRUNCATED] File content shortened.");
        return builder.ToString();
    }
}
