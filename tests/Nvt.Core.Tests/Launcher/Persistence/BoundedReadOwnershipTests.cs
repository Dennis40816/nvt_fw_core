// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Xunit;

namespace Nvt.Core.Tests.Launcher.Persistence;

/// <summary>Keeps one mapping from a changed file to the result of a bounded state read.</summary>
public sealed class BoundedReadOwnershipTests
{
    /// <summary>A reader that needs the short-read rule calls the shared state reader instead of repeating it.</summary>
    [Fact]
    public void OnlyTheSharedStateReaderMapsShortReads()
    {
        string source = Path.Combine(FindRepositoryRoot(), "src");

        string[] owners = [.. Directory.EnumerateFiles(source, "*.cs", SearchOption.AllDirectories)
            .Where(path => File.ReadLines(path).Any(line => line.Contains("ChangeKind == FileChangeKind.ShortRead", StringComparison.Ordinal)))
            .Select(path => Path.GetFileName(path))];

        Assert.Equal(["BoundedStateFile.cs"], owners);
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Nvt.Core.sln")))
        {
            directory = directory.Parent;
        }
        return directory?.FullName ?? throw new InvalidOperationException("Nvt.Core.sln was not found above the test output.");
    }
}
