// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Concurrent;
using Nvt.Core.LogConsole;
using Xunit;
using static Nvt.Core.Tests.LogConsole.StoreRegressionSupport;

namespace Nvt.Core.Tests.LogConsole;

/// <summary>Partial ownership transfers recover without replaying consumed work or losing leases.</summary>
public sealed class ApplyRecoveryTests
{
    /// <summary>Only untouched nodes are retried; an installed ring entry has exactly one group member.</summary>
    [Theory]
    [InlineData("BeforeInitialLease", false)]
    [InlineData("AfterInitialLease", false)]
    [InlineData("BeforeRingEnqueue", false)]
    [InlineData("AfterRingEnqueue", true)]
    [InlineData("AfterGroupEnqueue", true)]
    public async Task ApplyFailureAtEachOwnershipStepDoesNotRequeueTransferredContent(string step, bool installed)
    {
        using var fixture = new RecoveryFixture();
        var (first, content) = AddContent(fixture.Store);
        var untouched = fixture.Store.Add(LogLevel.Info, "app", "same");
        fixture.Arm(step);
        await fixture.FailAsync();
        using var previous = fixture.Store.CaptureSnapshot();
        Assert.Empty(previous.Entries);

        fixture.Run();
        using var recovered = fixture.Store.CaptureSnapshot();
        Assert.Equal(installed ? new[] { first, untouched } : [untouched], recovered.Entries.Select(e => e.EntryId));
        Assert.Equal(installed ? 0 : 1, content.Disposals);
        Assert.Equal((0, 0L), fixture.Store.PendingUsage);
        using var projection = ConsoleProjector.Project(recovered, new ConsoleFilter { Deduplicate = true }, new ConsoleViewState());
        Assert.Equal(installed ? 2 : 1, Assert.Single(projection.Rows).Count);
        fixture.Store.Clear();
        fixture.Run();
        recovered.Dispose();
        projection.Dispose();
        fixture.Run();
        Assert.Equal(1, content.Disposals);
    }

    /// <summary>An interrupted eviction must replace the consumer's complete retained view.</summary>
    [Theory]
    [InlineData("AfterRingDequeue")]
    [InlineData("BeforeReleaseRegistration")]
    [InlineData("BeforeRemovalRegistration")]
    public async Task EvictionFailureRequiresResetDelta(string step)
    {
        using var fixture = new RecoveryFixture(characters: 4);
        var (_, evicted) = AddContent(fixture.Store);
        fixture.Run();
        using var previous = fixture.Store.CaptureSnapshot();
        var retained = fixture.Store.Add(LogLevel.Info, "app", "same");
        fixture.Arm(step);
        await fixture.FailAsync();
        Assert.Equal("same", LogText.ReadAll(Assert.Single(previous.Entries).TextContent));

        fixture.Store.SetReady(true);
        fixture.Run();
        using var changes = fixture.Store.GetChangesSince(previous.Version);
        Assert.True(changes.RequiresReset);
        Assert.Equal(new[] { retained }, changes.AddedEntries.Select(e => e.EntryId));
        Assert.Empty(changes.RemovedEntryIds);
        Assert.Equal(1, changes.Snapshot.EvictedCount);
        previous.Dispose();
        fixture.Run();
        Assert.Equal(1, evicted.Disposals);
    }

    /// <summary>Repeated construction or installation failures cannot acknowledge the reset early.</summary>
    [Theory]
    [InlineData("AfterPublicationLease")]
    [InlineData("BeforePublicationInstallation")]
    public async Task PublicationFailureKeepsResetPendingUntilInstallation(string step)
    {
        using var fixture = new RecoveryFixture();
        fixture.Store.Add(LogLevel.Info, "app", "seed");
        fixture.Run();
        using var previous = fixture.Store.CaptureSnapshot();
        var added = fixture.Store.Add(LogLevel.Info, "app", "next");
        fixture.Arm(step, failures: 2);
        await fixture.FailAsync();
        using var firstFailure = fixture.Store.CaptureSnapshot();
        Assert.Equal(previous.Version, firstFailure.Version);
        fixture.Store.SetReady(true);
        await fixture.FailAsync();
        using var secondFailure = fixture.Store.CaptureSnapshot();
        Assert.Equal(previous.Version, secondFailure.Version);

        fixture.Run();
        using var changes = fixture.Store.GetChangesSince(previous.Version);
        Assert.True(changes.RequiresReset);
        Assert.Equal(new[] { previous.Entries[0].EntryId, added }, changes.AddedEntries.Select(e => e.EntryId));
        Assert.Empty(changes.RemovedEntryIds);
        fixture.Store.Add(LogLevel.Info, "app", "later");
        fixture.Run();
        using var later = fixture.Store.GetChangesSince(changes.Version);
        Assert.False(later.RequiresReset);
        Assert.Single(later.AddedEntries);
    }

    /// <summary>Failure cleanup releases temporary leases while readers keep their frozen content.</summary>
    [Theory]
    [InlineData("AfterRingDequeue")]
    [InlineData("BeforeReleaseRegistration")]
    [InlineData("AfterPublicationLease")]
    [InlineData("BeforePublicationInstallation")]
    public async Task RecoveryPreservesSnapshotLeasesAndCompletesOwnershipCleanup(string step)
    {
        using var fixture = new RecoveryFixture(characters: 4);
        var (_, first) = AddContent(fixture.Store);
        fixture.Run();
        using var frozen = fixture.Store.CaptureSnapshot();
        using var projection = ConsoleProjector.Project(frozen, new ConsoleFilter(), new ConsoleViewState());
        var (_, second) = AddContent(fixture.Store);
        fixture.Arm(step);
        await fixture.FailAsync();
        fixture.Store.SetReady(true);
        fixture.Run();
        Assert.Equal("same", LogText.ReadAll(Assert.Single(frozen.Entries).TextContent));
        Assert.Equal(0, first.Disposals);
        Assert.Equal(0, second.Disposals);

        fixture.Dispose();
        Assert.Equal(1, second.Disposals);
        frozen.Dispose();
        Assert.Equal(0, first.Disposals);
        Assert.Contains("same", ConsoleExportFormatter.FormatVisible(projection), StringComparison.Ordinal);
        projection.Dispose();
        fixture.Run();
        Assert.Equal(1, first.Disposals);
        Assert.Equal((0, 0L), fixture.Store.PendingUsage);
        Assert.Empty(fixture.Callbacks);
    }

    /// <summary>A transfer interrupted before eviction still enforces both budgets on an empty-work retry.</summary>
    [Theory]
    [InlineData("AfterRingEnqueue")]
    [InlineData("AfterGroupEnqueue")]
    public async Task RecoveryTrimsRingAfterLastWriteTransferFailure(string step)
    {
        using var fixture = new RecoveryFixture(characters: 4);
        fixture.Store.Add(LogLevel.Info, "app", "same");
        fixture.Run();
        using var previous = fixture.Store.CaptureSnapshot();
        var retained = fixture.Store.Add(LogLevel.Info, "app", "same");
        fixture.Arm(step);
        await fixture.FailAsync();
        fixture.Store.SetReady(true);
        fixture.Run();
        using var changes = fixture.Store.GetChangesSince(previous.Version);
        Assert.True(changes.RequiresReset);
        Assert.Equal(new[] { retained }, changes.AddedEntries.Select(e => e.EntryId));
        Assert.Equal(1, changes.Snapshot.EvictedCount);
        Assert.Equal((0, 0L), fixture.Store.PendingUsage);
    }

    /// <summary>A consumed Clear command cannot leave old-generation entries in the recovered publication.</summary>
    [Fact]
    public async Task ClearCleanupFailureFinishesOldGenerationReset()
    {
        using var fixture = new RecoveryFixture();
        var (_, first) = AddContent(fixture.Store);
        var (_, second) = AddContent(fixture.Store);
        fixture.Run();
        using var previous = fixture.Store.CaptureSnapshot();
        fixture.Store.Clear();
        fixture.Arm("BeforeReleaseRegistration");
        await fixture.FailAsync();
        fixture.Run();
        using var changes = fixture.Store.GetChangesSince(previous.Version);
        Assert.True(changes.RequiresReset);
        Assert.Empty(changes.AddedEntries);
        Assert.Empty(changes.RemovedEntryIds);
        Assert.Equal(fixture.Store.Generation, changes.Generation);
        Assert.Equal(0, changes.Snapshot.EvictedCount);
        Assert.Equal("same", LogText.ReadAll(previous.Entries[0].TextContent));
        previous.Dispose();
        fixture.Run();
        Assert.Equal(1, first.Disposals);
        Assert.Equal(1, second.Disposals);
    }

    private static (long Id, TestContent Content) AddContent(LogStore store)
    {
        TestContent? owned = new("same", 4);
        try
        {
            var content = owned;
            var id = store.Add(new LogWrite(LogLevel.Info, "app", content));
            Assert.True(id > 0);
            owned = null;
            return (id, content);
        }
        finally { owned?.Dispose(); }
    }

    // Tests execute writer callbacks themselves. Only the scheduler queue crosses threads.
    private sealed class RecoveryFixture : IDisposable
    {
        private LogStoreStep _step;
        private int _failures;
        private bool _disposed;
        internal ConcurrentQueue<Action> Callbacks { get; } = new();
        internal LogStore Store { get; }
        internal RecoveryFixture(long characters = 100)
            => Store = new LogStore(8, characters, 100, LogStoreTests.FixedClock(), Callbacks.Enqueue,
                LogText.Fingerprint, seams: new LogStoreSeams(step =>
                {
                    if (step != _step || _failures == 0) return;
                    _failures--;
                    throw new InvalidOperationException("Injected ownership failure.");
                }));

        internal void Arm(string step, int failures = 1)
        {
            _step = Enum.Parse<LogStoreStep>(step);
            _failures = failures;
        }

        internal void Run()
        {
            Assert.True(Store.WriterScheduled, "Expected a writer wake for recovery or cleanup.");
            Take(Callbacks)();
        }

        internal async Task FailAsync()
        {
            using var cancellation = CreateWaitCancellation();
            var capture = Store.CaptureLatestAsync(cancellation.Token).AsTask();
            Assert.False(capture.IsCompleted);
            var failures = _failures;
            Run();
            Assert.Equal(failures - 1, _failures);
            var failure = await Assert.ThrowsAsync<InvalidOperationException>(() => capture.WaitAsync(cancellation.Token));
            Assert.Equal("Injected ownership failure.", failure.Message);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _failures = 0;
            Store.Dispose();
            Run();
        }
    }
}
