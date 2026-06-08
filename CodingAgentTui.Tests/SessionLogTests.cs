using System;
using System.Collections.Generic;
using System.IO;
using CodingAgentTui;
using Xunit;

namespace CodingAgentTui.Tests;

public sealed class SessionLogTests {
    [Fact]
    public void FileAppLogger_WritesJsonLineEntries() {
        var tempDir = Path.Combine(Path.GetTempPath(), $"CodingAgentTuiSessionLogTests-{Guid.NewGuid()}");
        Directory.CreateDirectory(tempDir);
        string logPath;

        try {
            using (var logger = FileAppLogger.CreateDefault(
                       tempDir,
                       new DateTimeOffset(2026, 6, 7, 12, 0, 0, TimeSpan.Zero))) {
                logPath = logger.LogPath;
                logger.Info("agent", "run started", new Dictionary<string, string?> {
                    ["runId"] = "abc123"
                });

                logger.Error(
                    "agent",
                    "run failed",
                    new InvalidOperationException("boom"),
                    new Dictionary<string, string?> {
                        ["runId"] = "abc123"
                    });
            }

            var lines = File.ReadAllLines(logPath);

            Assert.Equal(2, lines.Length);
            Assert.Contains("\"level\":\"info\"", lines[0], StringComparison.Ordinal);
            Assert.Contains("\"category\":\"agent\"", lines[0], StringComparison.Ordinal);
            Assert.Contains("\"message\":\"run started\"", lines[0], StringComparison.Ordinal);
            Assert.Contains("\"runId\":\"abc123\"", lines[0], StringComparison.Ordinal);
            Assert.Contains("\"level\":\"error\"", lines[1], StringComparison.Ordinal);
            Assert.Contains("\"exceptionType\":\"InvalidOperationException\"", lines[1], StringComparison.Ordinal);
            Assert.Contains("\"exceptionMessage\":\"boom\"", lines[1], StringComparison.Ordinal);
        }
        finally {
            Directory.Delete(tempDir, true);
        }
    }
}
