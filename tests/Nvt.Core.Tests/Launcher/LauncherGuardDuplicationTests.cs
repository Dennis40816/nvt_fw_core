// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Text.RegularExpressions;
using Nvt.Core.TestSupport;
using Nvt.Core.Tests.LogConsole;
using Xunit;

namespace Nvt.Core.Tests.Launcher;

/// <summary>Limits duplicated inline argument guards and cancellation-only rethrows in Launcher.</summary>
public sealed partial class LauncherGuardDuplicationTests
{
    /// <summary>Launcher guard duplication cannot exceed the remaining inline throws and per-file rethrows.</summary>
    [Fact]
    public async Task LauncherGuardDuplicationStaysWithinBaseline()
    {
        string[] inlineThrowSamples =
        [
            "throw \n new\t ArgumentException \r\n(",
            "throw new System.ArgumentException(",
            "throw new global::System.ArgumentException(",
            "throw /* reason */ new // reason\n System.ArgumentException(",
            "/* \" */ throw new ArgumentException(",
            """var url = "https://example.test"; throw new ArgumentException(""",
            """var marker = "\"// /*"; throw new ArgumentException(""",
            """var marker = @"a ""//"" /*"; throw new ArgumentException(""",
            """"var marker = """// /*"""; throw new ArgumentException("""",
            """var quote = '"'; var slash = '/'; throw new ArgumentException(""",
        ];
        Assert.All(inlineThrowSamples, sample => Assert.Single(InlineArgumentThrowPattern().Matches(RemoveComments(sample))));
        string[] cancellationSamples =
        [
            "catch (OperationCanceledException) { throw; }",
            "catch (OperationCanceledException error) { throw; }",
            "catch (System.OperationCanceledException) { throw; }",
            "catch (System.OperationCanceledException error) { throw; }",
            "catch (global::System.OperationCanceledException) { throw; }",
            "catch\n(\nSystem\n.\nOperationCanceledException\n@error\n)\n{\nthrow\n;\n}",
            "catch (OperationCanceledException) { /* reason */ throw; }",
            "catch (OperationCanceledException) { // reason\n throw; }",
            "catch /* reason */ (OperationCanceledException) { throw /* reason */; }",
        ];
        Assert.All(cancellationSamples, sample => Assert.Single(CancellationRethrowPattern().Matches(RemoveComments(sample))));
        Assert.Empty(CancellationRethrowPattern().Matches(RemoveComments("catch (OperationCanceledException) { Cleanup(); throw; }")));
        string[] commentSamples =
        [
            "// throw new ArgumentException(\n// catch (OperationCanceledException) { throw; }",
            "/* throw new global::System.ArgumentException( catch (OperationCanceledException) { throw; } */",
            "th/* reason */row new ArgumentException( catch (OperationCanceledException) { th/* reason */row; }",
        ];
        Assert.All(commentSamples, sample =>
        {
            var text = RemoveComments(sample);
            Assert.Empty(InlineArgumentThrowPattern().Matches(text));
            Assert.Empty(CancellationRethrowPattern().Matches(text));
        });

        var root = ConsoleBehaviorTests.FindSourceRoot(
            Path.Combine("src", "Nvt.Core", "Nvt.Core.csproj"), new DirectoryInfo(AppContext.BaseDirectory));
        Assert.NotNull(root);
        var counts = await ReadCountsAsync(Path.Combine(root.FullName, "src", "Nvt.Core", "Launcher"));
        Assert.NotEmpty(counts);

        var total = counts.Sum(file => file.Throws);
        Assert.True(total <= 11,
            $"Launcher inline ArgumentException throws: {total} (maximum 11). Files: " +
            string.Join(", ", counts.Where(file => file.Throws > 0).Select(file => $"{file.Path}: {file.Throws}")));
        Assert.All(counts, file =>
        {
            var allowed = file.Path switch
            {
                "Repository/FileSystemManagedVersionRepository.Inventory.cs" => 1,
                "Verification/ManagedPackageVerifier.cs" => 1,
                "Windows/StableManagedExecutableLaunchLease.cs" => 2,
                _ => 0,
            };
            Assert.True(file.Rethrows <= allowed,
                $"{file.Path}: {file.Rethrows} cancellation-only rethrows (maximum {allowed}).");
        });
    }

    private static async Task<List<(string Path, int Throws, int Rethrows)>> ReadCountsAsync(string launcherRoot)
    {
        var counts = new List<(string Path, int Throws, int Rethrows)>();
        foreach (var path in Directory.EnumerateFiles(launcherRoot, "*.cs", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            var lines = await TestFiles.ReadLinesAsync(path, TestContext.Current.CancellationToken);
            var text = RemoveComments(string.Join('\n', lines));
            counts.Add((Path.GetRelativePath(launcherRoot, path).Replace('\\', '/'),
                InlineArgumentThrowPattern().Count(text), CancellationRethrowPattern().Count(text)));
        }
        return counts;
    }

    private static string RemoveComments(string text) =>
        LiteralsAndCommentsPattern().Replace(text, static match => match.Groups["comment"].Success ? " " : match.Value);

    [GeneratedRegex("""(?<raw>"{3,})[\s\S]*?\k<raw>|@"(?:[^"]|"")*"|"(?:\\[\s\S]|[^"\\])*"|'(?:\\[\s\S]|[^'\\])*'|(?<comment>//[^\r\n]*|/\*[\s\S]*?\*/)""", RegexOptions.CultureInvariant)]
    private static partial Regex LiteralsAndCommentsPattern();

    [GeneratedRegex(@"\bthrow\s+new\s+(?:(?:global\s*::\s*)?System\s*\.\s*)?ArgumentException\s*\(", RegexOptions.CultureInvariant)]
    private static partial Regex InlineArgumentThrowPattern();

    [GeneratedRegex(@"\bcatch\s*\(\s*(?:(?:global\s*::\s*)?System\s*\.\s*)?OperationCanceledException(?:\s+@?\w+)?\s*\)\s*\{\s*throw\s*;\s*\}", RegexOptions.CultureInvariant)]
    private static partial Regex CancellationRethrowPattern();
}
