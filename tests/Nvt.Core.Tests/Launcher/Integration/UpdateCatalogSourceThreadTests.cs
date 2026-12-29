// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Launcher.Integration;
using Xunit;

namespace Nvt.Core.Tests.Launcher.Integration;

/// <summary>Checks which thread a catalog load blocks.</summary>
public sealed class UpdateCatalogSourceThreadTests
{
    /// <summary>The configured paths are never inspected on the thread that asked for the catalog.</summary>
    [Fact]
    public void PathInspectionLeavesTheCallerThread()
    {
        int inspectedOn = 0;
        IUpdateCatalogSource source = UpdateSources.Catalog("catalog.json", 128,
            (_, _) => throw new InvalidOperationException(), () => inspectedOn = Environment.CurrentManagedThreadId);
        string root = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        UpdateCatalogLoadResult? loaded = null;
        var caller = new Thread(() =>
            loaded = source.LoadAsync(root, CancellationToken.None).AsTask().GetAwaiter().GetResult());

        caller.Start();
        caller.Join();

        Assert.Equal(UpdateCatalogLoadIssue.SourceMissing, loaded!.Issue);
        Assert.NotEqual(0, inspectedOn);
        Assert.NotEqual(caller.ManagedThreadId, inspectedOn);
    }
}
