// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Launcher.Integration;
using Nvt.Core.Tests.LogConsole;
using Nvt.Core.TestSupport;
using Xunit;

namespace Nvt.Core.Tests.Launcher.Integration;

/// <summary>Checks how catalog loads leave the UI thread and respond to cancellation.</summary>
public sealed class UpdateCatalogSourceThreadTests
{
    /// <summary>Both catalog entry points inspect paths on the pool even with a UI synchronization context.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PathInspectionLeavesTheCallerThread(bool exactPath)
    {
        await using TestWorkspace workspace = TestWorkspace.Create();
        CancellationToken token = TestContext.Current.CancellationToken;
        using var caller = new SingleThreadPump(token);
        bool inspectedOnPool = false;
        IUpdateCatalogSource source = UpdateSources.Catalog("catalog.json", 128,
            (_, _) => throw new InvalidOperationException(), () => inspectedOnPool = Thread.CurrentThread.IsThreadPoolThread);

        await caller.Run(async () =>
        {
            UpdateCatalogLoadResult loaded = exactPath
                ? await source.LoadCatalogAsync(workspace.GetPath("catalog.json"), token)
                : await source.LoadAsync(workspace.RootPath, token);
            Assert.Equal(UpdateCatalogLoadIssue.SourceMissing, loaded.Issue);
        });

        Assert.True(inspectedOnPool);
    }

    /// <summary>Reading the file registry that selects a catalog must also leave the UI thread.</summary>
    [Fact]
    public async Task FileRegistryInspectionLeavesTheCallerThread()
    {
        await using TestWorkspace workspace = TestWorkspace.Create();
        CancellationToken token = TestContext.Current.CancellationToken;
        using var caller = new SingleThreadPump(token);
        bool inspectedOnPool = false;
        var registry = new UpdateSources.Registry(workspace.GetPath("registry.json"), 128,
            (_, _) => throw new InvalidOperationException(), client: null,
            inspecting: () => inspectedOnPool = Thread.CurrentThread.IsThreadPoolThread);

        await caller.Run(async () =>
        {
            UpdateSourceRegistryLoadResult loaded = await registry.LoadAsync(token);
            Assert.Equal(UpdateSourceRegistryLoadIssue.RegistryMissing, loaded.Issue);
        });

        Assert.True(inspectedOnPool);
    }

    /// <summary>Cancellation as the worker starts takes precedence over a missing file.</summary>
    [Fact]
    public async Task CancellationBeforePathInspectionStopsQueuedLoad()
    {
        await using TestWorkspace workspace = TestWorkspace.Create();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        IUpdateCatalogSource source = UpdateSources.Catalog("catalog.json", 128,
            (_, _) => throw new InvalidOperationException(), cancellation.Cancel);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => source.LoadAsync(workspace.RootPath, cancellation.Token).AsTask());
    }
}
