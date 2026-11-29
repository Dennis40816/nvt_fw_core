// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Persistence;
using Nvt.Core.TestSupport;
using Xunit;

namespace Nvt.Core.Tests.Persistence;

/// <summary>Verifies that failing cancellation callbacks cannot discard a superseding save request.</summary>
public sealed class LatestSnapshotPersistenceCoordinatorCancellationCallbackTests
{
    /// <summary>Queue saves the newer snapshot and retains a superseded save's cancellation callback failure.</summary>
    [Fact]
    public Task QueueSavesNewerSnapshotWhenCancellationCallbackThrows() =>
        VerifySupersessionAsync(coordinator => coordinator.Queue("newer"), "newer");

    /// <summary>Retry returns true and saves the latest capture despite a superseded save's callback failure.</summary>
    [Fact]
    public Task TryRetrySavesLatestSnapshotWhenCancellationCallbackThrows() =>
        VerifySupersessionAsync(coordinator => Assert.True(coordinator.TryRetry()), "first");

    private static async Task VerifySupersessionAsync(
        Action<LatestSnapshotPersistenceCoordinator<string>> supersede,
        string expectedSnapshot)
    {
        var firstStarted = new SignalWait("first save registered cancellation callback");
        var releaseFirst = new SignalWait("release superseded save");
        var callbackFailure = new InvalidOperationException("synthetic cancellation callback failure");
        // The serial save tail owns these lists; assertions read them while gated or after completion.
        List<string> attempted = [];
        List<string> saved = [];
        List<(Exception? Failure, long Generation)> outcomes = [];
        var coordinator = new LatestSnapshotPersistenceCoordinator<string>(
            async (snapshot, cancellationToken) =>
            {
                attempted.Add(snapshot);
                if (attempted.Count == 1)
                {
                    using CancellationTokenRegistration registration =
                        cancellationToken.Register(() => throw callbackFailure);
                    firstStarted.Set();
                    await releaseFirst.WaitAsync(TestContext.Current.CancellationToken);
                    cancellationToken.ThrowIfCancellationRequested();
                }

                saved.Add(snapshot);
            },
            static snapshot => snapshot,
            (failure, generation) => outcomes.Add((failure, generation)));

        coordinator.Queue("first");
        try
        {
            await firstStarted.WaitAsync(TestContext.Current.CancellationToken);
            supersede(coordinator);

            AggregateException failure = Assert.IsType<AggregateException>(coordinator.LastFailure);
            Assert.Same(callbackFailure, Assert.Single(failure.InnerExceptions));
            Assert.False(coordinator.IsCurrentGeneration(1));
            Assert.True(coordinator.IsCurrentGeneration(2));
            Assert.Equal(["first"], attempted);
            Assert.Empty(saved);
            Assert.Empty(outcomes);
            Task completion = coordinator.CompleteAsync();
            Assert.False(completion.IsCompleted);

            releaseFirst.Set();
            await SignalWait.WaitAsync(completion, "completion after cancellation callback failure",
                cancellationToken: TestContext.Current.CancellationToken);

            Assert.True(completion.IsCompletedSuccessfully);
            Assert.Equal(["first", expectedSnapshot], attempted);
            Assert.Equal([expectedSnapshot], saved);
            Assert.Equal([(null, 2L)], outcomes);
            Assert.Same(failure, coordinator.LastFailure);
        }
        finally
        {
            releaseFirst.Set();
            await SignalWait.WaitAsync(coordinator.CompleteAsync(), "cancellation callback test cleanup",
                cancellationToken: TestContext.Current.CancellationToken);
        }
    }
}
