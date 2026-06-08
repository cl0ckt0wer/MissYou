using System.Text;
using System.Text.Json;

namespace CodingAgentTui;

public interface IAppLogger {
    string? LogPath { get; }

    void Info(
        string category,
        string message,
        IReadOnlyDictionary<string, string?>? properties = null);

    void Error(
        string category,
        string message,
        Exception exception,
        IReadOnlyDictionary<string, string?>? properties = null);
}

public sealed class NullAppLogger : IAppLogger {
    public static NullAppLogger Instance { get; } = new();

    private NullAppLogger() {
    }

    public string? LogPath => null;

    public void Info(
        string category,
        string message,
        IReadOnlyDictionary<string, string?>? properties = null) {
    }

    public void Error(
        string category,
        string message,
        Exception exception,
        IReadOnlyDictionary<string, string?>? properties = null) {
    }
}

public sealed class FileAppLogger : IAppLogger, IDisposable {
    private static readonly Encoding Utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

    private readonly object _gate = new();
    private bool _disposed;

    public FileAppLogger(string logPath) {
        LogPath = Path.GetFullPath(logPath);
        Directory.CreateDirectory(Path.GetDirectoryName(LogPath) ?? ".");
        File.AppendAllText(LogPath, string.Empty, Utf8NoBom);
    }

    public string LogPath { get; }

    public static FileAppLogger CreateDefault(
        string? repositoryRoot = null,
        DateTimeOffset? timestamp = null) {
        var root = repositoryRoot ?? Directory.GetCurrentDirectory();
        var now = timestamp ?? DateTimeOffset.Now;
        var fileName = $"session-{now:yyyyMMdd-HHmmss-fff}.jsonl";
        return new FileAppLogger(Path.Combine(root, ".missyou", "logs", fileName));
    }

    public void Info(
        string category,
        string message,
        IReadOnlyDictionary<string, string?>? properties = null) {
        Write("info", category, message, properties);
    }

    public void Error(
        string category,
        string message,
        Exception exception,
        IReadOnlyDictionary<string, string?>? properties = null) {
        var mergedProperties = CopyProperties(properties);
        mergedProperties["exceptionType"] = exception.GetType().Name;
        mergedProperties["exceptionMessage"] = exception.Message;

        Write("error", category, message, mergedProperties);
    }

    public void Dispose() {
        lock (_gate) {
            _disposed = true;
        }
    }

    private void Write(
        string level,
        string category,
        string message,
        IReadOnlyDictionary<string, string?>? properties) {
        var entry = new Dictionary<string, object?> {
            ["timestamp"] = DateTimeOffset.UtcNow.ToString("O"),
            ["level"] = level,
            ["category"] = category,
            ["message"] = message,
            ["properties"] = CopyProperties(properties)
        };

        var line = JsonSerializer.Serialize(entry);
        lock (_gate) {
            ObjectDisposedException.ThrowIf(_disposed, this);
            File.AppendAllText(LogPath, line + Environment.NewLine, Utf8NoBom);
        }
    }

    private static Dictionary<string, string?> CopyProperties(
        IReadOnlyDictionary<string, string?>? properties) {
        return properties is null
            ? new Dictionary<string, string?>(StringComparer.Ordinal)
            : new Dictionary<string, string?>(properties, StringComparer.Ordinal);
    }
}
