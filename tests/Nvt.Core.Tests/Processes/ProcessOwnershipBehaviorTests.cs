// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Processes;
using Xunit;

namespace Nvt.Core.Tests.Processes;

/// <summary>Environment lookup and borrowed reader ownership contracts.</summary>
public sealed class ProcessOwnershipBehaviorTests
{
    /// <summary>Windows environment lookup ignores name casing even when the source dictionary does not.</summary>
    [Fact]
    public void WindowsEnvironmentSnapshotIgnoresNameCase()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows environment names ignore case.");
        var environment = new Dictionary<string, string>(StringComparer.Ordinal) { ["Path"] = "tools" };

        var request = new ExternalProcessStartInfo("tool", "work", [], TimeSpan.FromSeconds(1), environment);

        Assert.NotNull(request.EnvironmentOverride);
        Assert.Equal("tools", request.EnvironmentOverride["PATH"]);
    }

    /// <summary>Completing a drain leaves disposal of the supplied reader to its caller.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("one line")]
    public async Task CompletedDrainLeavesBorrowedReaderOpen(string input)
    {
        using var reader = new StringReader(input);

        _ = await BoundedProcessOutputReader.DrainAsync(reader, TestContext.Current.CancellationToken);

        Assert.Equal(-1, reader.Peek());
    }
}
