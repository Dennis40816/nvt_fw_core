// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Persistence;
using Nvt.Core.TestSupport;
using Xunit;

namespace Nvt.Core.Tests.Persistence;

public sealed class SnapshotFailureContractTests
{
    [Fact]
    public async Task FailedCapturePreservesLatestSaveAndRetrySnapshot()
    {
        var started = new SignalWait("save started");
        var release = new SignalWait("release save");
        var failure = new InvalidOperationException("Capture failed.");
        var saved = new List<string>();
        CancellationToken saveToken = default;
        var coordinator = new LatestSnapshotPersistenceCoordinator<string>(
            async (snapshot, token) =>
            {
                saveToken = token;
                started.Set();
                await release.WaitAsync(TestContext.Current.CancellationToken);
                token.ThrowIfCancellationRequested();
                saved.Add(snapshot);
            },
            snapshot => snapshot == "rejected" ? throw failure : snapshot);

        coordinator.Queue("original");
        try
        {
            await started.WaitAsync(TestContext.Current.CancellationToken);
            Task tail = coordinator.WaitForIdleAsync();

            Assert.Same(failure, Assert.Throws<InvalidOperationException>(() => coordinator.Queue("rejected")));

            Assert.False(saveToken.IsCancellationRequested);
            Assert.Same(tail, coordinator.WaitForIdleAsync());
            Assert.True(coordinator.IsCurrentGeneration(1));
            release.Set();
            await SignalWait.WaitAsync(tail, "original save", cancellationToken: TestContext.Current.CancellationToken);
            Assert.True(coordinator.TryRetry());
            await SignalWait.WaitAsync(coordinator.CompleteAsync(), "retry", cancellationToken: TestContext.Current.CancellationToken);
            Assert.Equal(["original", "original"], saved);
            Assert.Null(coordinator.LastFailure);
        }
        finally
        {
            release.Set();
            await SignalWait.WaitAsync(coordinator.CompleteAsync(), "cleanup", cancellationToken: TestContext.Current.CancellationToken);
        }
    }

    [Fact]
    public async Task SupersededFaultIsRetainedWithoutPublishingAStaleOutcome()
    {
        var started = new SignalWait("old save started");
        var release = new SignalWait("release old save");
        var failure = new IOException("Old save failed after supersession.");
        var saved = new List<string>();
        var outcomes = new List<(Exception? Failure, long Generation)>();
        var saves = new Dictionary<string, Func<Task>>(StringComparer.Ordinal)
        {
            ["old"] = async () =>
            {
                started.Set();
                await release.WaitAsync(TestContext.Current.CancellationToken);
                throw failure;
            },
            ["latest"] = () => Task.CompletedTask,
        };
        var coordinator = new LatestSnapshotPersistenceCoordinator<string>(
            async (snapshot, _) =>
            {
                saved.Add(snapshot);
                await saves[snapshot]();
            },
            static snapshot => snapshot,
            (error, generation) => outcomes.Add((error, generation)));

        coordinator.Queue("old");
        try
        {
            await started.WaitAsync(TestContext.Current.CancellationToken);
            coordinator.Queue("latest");
            release.Set();
            await SignalWait.WaitAsync(coordinator.CompleteAsync(), "latest save", cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(["old", "latest"], saved);
            Assert.Equal([(null, 2L)], outcomes);
            Assert.Same(failure, coordinator.LastFailure);
        }
        finally
        {
            release.Set();
            await SignalWait.WaitAsync(coordinator.CompleteAsync(), "cleanup", cancellationToken: TestContext.Current.CancellationToken);
        }
    }
}
