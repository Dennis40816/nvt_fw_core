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
        Assert.Single(InlineArgumentThrowPattern().Matches("throw \n new\t ArgumentException \r\n("));
        string[] cancellationSamples =
        [
            "catch (OperationCanceledException) { throw; }",
            "catch (OperationCanceledException error) { throw; }",
            "catch (System.OperationCanceledException) { throw; }",
            "catch (System.OperationCanceledException error) { throw; }",
            "catch\n(\nSystem\n.\nOperationCanceledException\n@error\n)\n{\nthrow\n;\n}",
        ];
        Assert.All(cancellationSamples, sample => Assert.Single(CancellationRethrowPattern().Matches(sample)));
        Assert.Empty(CancellationRethrowPattern().Matches("catch (OperationCanceledException) { Cleanup(); throw; }"));

        var root = ConsoleBehaviorTests.FindSourceRoot(
            Path.Combine("src", "Nvt.Core", "Nvt.Core.csproj"), new DirectoryInfo(AppContext.BaseDirectory));
        Assert.NotNull(root);
        var counts = await ReadCountsAsync(Path.Combine(root.FullName, "src", "Nvt.Core", "Launcher"));
        Assert.NotEmpty(counts);

        var total = counts.Sum(file => file.Throws);
        Assert.True(total <= 13,
            $"Launcher inline ArgumentException throws: {total} (maximum 13). Files: " +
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
            var text = string.Join('\n', lines);
            counts.Add((Path.GetRelativePath(launcherRoot, path).Replace('\\', '/'),
                InlineArgumentThrowPattern().Count(text), CancellationRethrowPattern().Count(text)));
        }
        return counts;
    }

    [GeneratedRegex(@"\bthrow\s+new\s+ArgumentException\s*\(", RegexOptions.CultureInvariant)]
    private static partial Regex InlineArgumentThrowPattern();

    [GeneratedRegex(@"\bcatch\s*\(\s*(?:System\s*\.\s*)?OperationCanceledException(?:\s+@?\w+)?\s*\)\s*\{\s*throw\s*;\s*\}", RegexOptions.CultureInvariant)]
    private static partial Regex CancellationRethrowPattern();
}
