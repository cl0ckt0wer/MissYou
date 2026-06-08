using System;
using System.IO;
using System.Text;
using CodingAgentTui;
using Xunit;

namespace CodingAgentTui.Tests;

public sealed class ToolsTests {
    [Fact]
    public void ListFiles_ReturnsVisibleRepositoryEntries() {
        using var repo = TempRepo.Create();
        repo.WriteFile("alpha.txt", "alpha");
        repo.CreateDirectory("bin");
        repo.CreateDirectory("obj");
        repo.CreateDirectory(".git");
        repo.CreateDirectory(".missyou");
        var registry = new DemoToolRegistry(repo.Root);

        var result = registry.Execute(Call("list_files", ("path", ".")));

        Assert.True(result.Success);
        Assert.NotNull(result.Details);
        Assert.Contains("alpha.txt", result.Details, StringComparison.Ordinal);
        Assert.DoesNotContain("bin", result.Details, StringComparison.Ordinal);
        Assert.DoesNotContain("obj", result.Details, StringComparison.Ordinal);
        Assert.DoesNotContain(".git", result.Details, StringComparison.Ordinal);
        Assert.DoesNotContain(".missyou", result.Details, StringComparison.Ordinal);
    }

    [Fact]
    public void ReadFile_ReturnsRepositoryFileContents() {
        using var repo = TempRepo.Create();
        repo.WriteFile("notes.txt", "alpha\nbeta\n");
        var registry = new DemoToolRegistry(repo.Root);

        var result = registry.Execute(Call("read_file", ("path", "notes.txt")));

        Assert.True(result.Success);
        Assert.Equal("Read 3 lines from notes.txt", result.Summary);
        Assert.Equal("alpha\nbeta\n", result.Details);
    }

    [Fact]
    public void ReadFile_RejectsAbsolutePathOutsideRepository() {
        using var repo = TempRepo.Create();
        var outsideFile = Path.Combine(Path.GetTempPath(), $"CodingAgentTuiOutside-{Guid.NewGuid()}.txt");
        File.WriteAllText(outsideFile, "secret");

        try {
            var registry = new DemoToolRegistry(repo.Root);

            var result = registry.Execute(Call("read_file", ("path", outsideFile)));

            Assert.False(result.Success);
            Assert.Equal("path_rejected", result.ErrorCode);
            Assert.Contains("escapes the repository root", result.Details, StringComparison.Ordinal);
        }
        finally {
            File.Delete(outsideFile);
        }
    }

    [Fact]
    public void ReadFile_RejectsGeneratedFolders() {
        using var repo = TempRepo.Create();
        repo.WriteFile(Path.Combine("obj", "debug.txt"), "generated");
        var registry = new DemoToolRegistry(repo.Root);

        var result = registry.Execute(Call("read_file", ("path", "obj/debug.txt")));

        Assert.False(result.Success);
        Assert.Equal("path_rejected", result.ErrorCode);
        Assert.Contains("bin/obj", result.Details, StringComparison.Ordinal);
    }

    [Fact]
    public void ReadFile_RejectsOversizedFiles() {
        using var repo = TempRepo.Create();
        repo.WriteFile("large.txt", new string('x', 70_000));
        var registry = new DemoToolRegistry(repo.Root);

        var result = registry.Execute(Call("read_file", ("path", "large.txt")));

        Assert.False(result.Success);
        Assert.Equal("file_too_large", result.ErrorCode);
    }

    [Fact]
    public void SearchText_ReturnsLiteralCaseInsensitiveMatches() {
        using var repo = TempRepo.Create();
        repo.WriteFile("a.txt", "Alpha\nBeta\n");
        repo.WriteFile(Path.Combine("src", "b.txt"), "beta gamma\n");
        repo.WriteFile(Path.Combine("bin", "generated.txt"), "beta hidden\n");
        var registry = new DemoToolRegistry(repo.Root);

        var result = registry.Execute(Call("search_text", ("pattern", "beta"), ("path", ".")));

        Assert.True(result.Success);
        Assert.Equal("2 matches for \"beta\"", result.Summary);
        Assert.NotNull(result.Details);
        Assert.Contains("a.txt:2: Beta", result.Details, StringComparison.Ordinal);
        Assert.Contains($"src{Path.DirectorySeparatorChar}b.txt:1: beta gamma", result.Details, StringComparison.Ordinal);
        Assert.DoesNotContain("generated.txt", result.Details, StringComparison.Ordinal);
    }

    [Fact]
    public void SearchText_ReturnsNoMatchesClearly() {
        using var repo = TempRepo.Create();
        repo.WriteFile("a.txt", "Alpha\n");
        var registry = new DemoToolRegistry(repo.Root);

        var result = registry.Execute(Call("search_text", ("pattern", "missing"), ("path", ".")));

        Assert.True(result.Success);
        Assert.Equal("0 matches for \"missing\"", result.Summary);
        Assert.Equal("(no matches)", result.Details);
    }

    [Fact]
    public void SearchText_TruncatesLongMatchDetails() {
        using var repo = TempRepo.Create();
        repo.WriteFile("a.txt", $"prefix beta {new string('x', 5_000)}");
        var registry = new DemoToolRegistry(repo.Root);

        var result = registry.Execute(Call("search_text", ("pattern", "beta"), ("path", ".")));

        Assert.True(result.Success);
        Assert.NotNull(result.Details);
        Assert.True(result.Details.Length < 4_200);
        Assert.Contains("[TRUNCATED]", result.Details, StringComparison.Ordinal);
    }

    [Fact]
    public void ListFiles_SummaryShowsTotalAndIndicatesTruncation() {
        using var repo = TempRepo.Create();
        for (var i = 1; i <= 15; i++) {
            repo.WriteFile($"file{i:00}.txt", "ok");
        }

        var registry = new DemoToolRegistry(repo.Root);

        var result = registry.Execute(Call("list_files", ("path", ".")));

        Assert.True(result.Success);
        Assert.Equal("15 top-level entries (showing first 12)", result.Summary);
        Assert.NotNull(result.Details);
        Assert.Contains("file01.txt", result.Details, StringComparison.Ordinal);
        Assert.Contains("file12.txt", result.Details, StringComparison.Ordinal);
        Assert.DoesNotContain("file13.txt", result.Details, StringComparison.Ordinal);
    }

    [Fact]
    public void SearchText_ReportsAtLeastMaxMatchesWhenTruncated() {
        using var repo = TempRepo.Create();
        var lines = new StringBuilder();
        for (var i = 0; i < 30; i++) {
            lines.AppendLine("alpha line");
        }

        repo.WriteFile("a.txt", lines.ToString());
        var registry = new DemoToolRegistry(repo.Root);

        var result = registry.Execute(Call("search_text", ("pattern", "alpha"), ("path", ".")));

        Assert.True(result.Success);
        Assert.Equal("at least 20 matches for \"alpha\"", result.Summary);
        Assert.Contains("[TRUNCATED] Search stopped at the match limit.", result.Details, StringComparison.Ordinal);
        Assert.Contains("a.txt:1: alpha line", result.Details, StringComparison.Ordinal);
    }

    [Fact]
    public void UnknownTool_IsDenied() {
        using var repo = TempRepo.Create();
        var registry = new DemoToolRegistry(repo.Root);

        var result = registry.Execute(Call("write_file", ("path", "a.txt")));

        Assert.False(result.Success);
        Assert.Equal("tool_denied", result.ErrorCode);
    }

    [Fact]
    public void ReadFile_RejectsSymlinkDirectoryEscapingRepositoryWhenSupported() {
        using var repo = TempRepo.Create();
        using var outside = TempRepo.Create();
        outside.WriteFile("secret.txt", "secret");
        var linkPath = Path.Combine(repo.Root, "linked-out");

        try {
            Directory.CreateSymbolicLink(linkPath, outside.Root);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
            return;
        }

        var registry = new DemoToolRegistry(repo.Root);

        var result = registry.Execute(Call("read_file", ("path", "linked-out/secret.txt")));

        Assert.False(result.Success);
        Assert.Equal("path_rejected", result.ErrorCode);
        Assert.Contains("link target escapes", result.Details, StringComparison.Ordinal);
    }

    private static ToolCall Call(string name, params (string Name, string Value)[] arguments) {
        var dictionary = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (nameKey, value) in arguments) {
            dictionary[nameKey] = value;
        }

        return new ToolCall("tool-1", name, dictionary, name);
    }

    private sealed class TempRepo : IDisposable {
        private TempRepo(string root) {
            Root = root;
        }

        public string Root { get; }

        public static TempRepo Create() {
            var root = Path.Combine(Path.GetTempPath(), $"CodingAgentTuiToolsTests-{Guid.NewGuid()}");
            Directory.CreateDirectory(root);
            return new TempRepo(root);
        }

        public void CreateDirectory(string relativePath) {
            Directory.CreateDirectory(Path.Combine(Root, relativePath));
        }

        public void WriteFile(string relativePath, string contents) {
            var path = Path.Combine(Root, relativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, contents);
        }

        public void Dispose() {
            try {
                Directory.Delete(Root, recursive: true);
            }
            catch (IOException) {
            }
            catch (UnauthorizedAccessException) {
            }
        }
    }
}
