// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Concurrent;
using Nvt.Core.LogConsole;
using Xunit;
using static Nvt.Core.Tests.LogConsole.StoreRegressionSupport;

namespace Nvt.Core.Tests.LogConsole;

/// <summary>A writer step that fails partway through an ownership transfer recovers without duplicates or lost leases.</summary>
public sealed class ApplyRecoveryTests
{
    /// <summary>Transferred writes are never applied twice, and an untouched write is retried once.</summary>
    /// <param name="step">The writer step that fails once.</param>
    [Theory]
    [InlineData(nameof(LogStore.WriterStep.BeforeCommit))]
    [InlineData(nameof(LogStore.WriterStep.BeforeEviction))]
    [InlineData(nameof(LogStore.WriterStep.BeforeRemovalRecord))]
    [InlineData(nameof(LogStore.WriterStep.AfterPublicationLeases))]
    public void ApplyFailureAtEachOwnershipStepDoesNotRequeueTransferredContent(string step)
    {
        using var fixture = new FaultyStore(entries: 3);
        var (_, seed) = AddContent(fixture.Store, "seed");
        var (_, older) = AddContent(fixture.Store, "older");
        fixture.Run();
        var (first, firstContent) = AddContent(fixture.Store, "same");
        var (second, secondContent) = AddContent(fixture.Store, "same");
        fixture.Arm(Enum.Parse<LogStore.WriterStep>(step));
        fixture.Run();
        Assert.Equal(0, fixture.RemainingFailures);

        // A new write is still admitted and starts the writer turn that recovers. It joins the recovered group,
        // so the group has no extra or missing member.
        var third = fixture.Store.Add(LogLevel.Info, "app", "same");
        Assert.True(third > 0);
        fixture.Run();
        using (var recovered = fixture.Store.CaptureSnapshot())
        {
            Assert.Equal(new[] { first, second, third }, recovered.Entries.Select(entry => entry.EntryId));
            Assert.All(recovered.Entries, entry => Assert.Equal(first, entry.GroupId));
            Assert.Equal(2, recovered.EvictedCount);
        }
        Assert.Equal((0, 0L), fixture.Store.PendingUsage);
        Assert.Equal(1, seed.Disposals);
        Assert.Equal(1, older.Disposals);
        Assert.Equal(0, firstContent.Disposals);
        fixture.Dispose();
        Assert.Equal(1, firstContent.Disposals);
        Assert.Equal(1, secondContent.Disposals);
    }

    /// <summary>A failed turn stops charging its ring entries as pending, so the next write is admitted and recovers.</summary>
    [Fact]
    public void FailedTurnKeepsAdmissionOpenForTheNextWrite()
    {
        using var fixture = new FaultyStore(entries: 2);
        Assert.True(fixture.Store.Add(LogLevel.Info, "app", "first") > 0);
        var second = fixture.Store.Add(LogLevel.Info, "app", "second");
        fixture.Arm(LogStore.WriterStep.AfterPublicationLeases);
        fixture.Run();
        Assert.Equal((0, 0L), fixture.Store.PendingUsage);

        var third = fixture.Store.Add(LogLevel.Info, "app", "third");
        Assert.True(third > 0);
        fixture.Run();
        using var recovered = fixture.Store.CaptureSnapshot();
        Assert.Equal(new[] { second, third }, recovered.Entries.Select(entry => entry.EntryId));
        Assert.Equal(1, recovered.EvictedCount);
    }

    /// <summary>An interrupted eviction makes the next delta replace the consumer's whole retained view.</summary>
    /// <param name="step">The eviction step that fails once.</param>
    [Theory]
    [InlineData(nameof(LogStore.WriterStep.BeforeEviction))]
    [InlineData(nameof(LogStore.WriterStep.BeforeRemovalRecord))]
    public void EvictionFailureRequiresResetDelta(string step)
    {
        using var fixture = new FaultyStore(characters: 8);
        var (_, evicted) = AddContent(fixture.Store, "seed");
        fixture.Run();
        using var previous = fixture.Store.CaptureSnapshot();
        var (retained, _) = AddContent(fixture.Store, "middle");
        fixture.Arm(Enum.Parse<LogStore.WriterStep>(step));
        fixture.Run();
        Assert.Equal(0, fixture.RemainingFailures);
        using (var unchanged = fixture.Store.CaptureSnapshot()) Assert.Equal(previous.Version, unchanged.Version);

        // A failed turn without remaining work waits for the next writer turn, here started by a write.
        var (next, _) = AddContent(fixture.Store, "ok");
        fixture.Run();
        using (var changes = fixture.Store.GetChangesSince(previous.Version))
        {
            Assert.True(changes.RequiresReset);
            Assert.Equal(new[] { retained, next }, changes.AddedEntries.Select(entry => entry.EntryId));
            Assert.Empty(changes.RemovedEntryIds);
            Assert.Equal(1, changes.Snapshot.EvictedCount);
            Assert.Equal("seed", LogText.ReadAll(Assert.Single(previous.Entries).TextContent));

            // The installed reset clears the requirement, so the next delta is incremental again.
            var (last, _) = AddContent(fixture.Store, "z");
            fixture.Run();
            using var incremental = fixture.Store.GetChangesSince(changes.Version);
            Assert.False(incremental.RequiresReset);
            Assert.Equal(new[] { last }, incremental.AddedEntries.Select(entry => entry.EntryId));
            Assert.Equal(new[] { retained }, incremental.RemovedEntryIds);
        }
        Assert.Equal(0, evicted.Disposals);
        previous.Dispose();
        fixture.Run();
        Assert.Equal(1, evicted.Disposals);
    }

    /// <summary>Repeated publication failures keep the reset until a publication is installed.</summary>
    [Fact]
    public void PublicationFailureKeepsResetPendingUntilInstallation()
    {
        using var fixture = new FaultyStore();
        var (seed, seedContent) = AddContent(fixture.Store, "seed");
        fixture.Run();
        using var previous = fixture.Store.CaptureSnapshot();
        var (added, addedContent) = AddContent(fixture.Store, "next");
        fixture.Arm(LogStore.WriterStep.AfterPublicationLeases, failures: 2);
        fixture.Run();

        // Each write starts one writer turn. The first of them fails again, and the reset stays pending.
        var retry = fixture.Store.Add(LogLevel.Info, "app", "retry");
        fixture.Run();
        Assert.Equal(0, fixture.RemainingFailures);
        using (var unchanged = fixture.Store.CaptureSnapshot()) Assert.Equal(previous.Version, unchanged.Version);
        var recovered = fixture.Store.Add(LogLevel.Info, "app", "recovered");
        fixture.Run();

        using (var changes = fixture.Store.GetChangesSince(previous.Version))
        {
            Assert.Equal(previous.Version + 1, changes.Version);
            Assert.True(changes.RequiresReset);
            Assert.Equal(new[] { seed, added, retry, recovered }, changes.AddedEntries.Select(entry => entry.EntryId));
            Assert.Empty(changes.RemovedEntryIds);

            var later = fixture.Store.Add(LogLevel.Info, "app", "later");
            fixture.Run();
            using var incremental = fixture.Store.GetChangesSince(changes.Version);
            Assert.False(incremental.RequiresReset);
            Assert.Equal(new[] { later }, incremental.AddedEntries.Select(entry => entry.EntryId));
        }
        Assert.Equal(0, seedContent.Disposals);
        Assert.Equal(0, addedContent.Disposals);

        // Exactly one disposal each shows that the failed publications released their leases.
        previous.Dispose();
        fixture.Dispose();
        Assert.Equal(1, seedContent.Disposals);
        Assert.Equal(1, addedContent.Disposals);
    }

    /// <summary>Recovery keeps earlier snapshots and projections readable and still disposes each content once.</summary>
    /// <param name="step">The writer step that fails once.</param>
    [Theory]
    [InlineData(nameof(LogStore.WriterStep.BeforeCommit))]
    [InlineData(nameof(LogStore.WriterStep.BeforeEviction))]
    [InlineData(nameof(LogStore.WriterStep.BeforeRemovalRecord))]
    [InlineData(nameof(LogStore.WriterStep.AfterPublicationLeases))]
    public void RecoveryPreservesSnapshotLeasesAndCompletesOwnershipCleanup(string step)
    {
        using var fixture = new FaultyStore(characters: 8);
        var (_, first) = AddContent(fixture.Store, "seed");
        fixture.Run();
        using var frozen = fixture.Store.CaptureSnapshot();
        using var projection = ConsoleProjector.Project(frozen, new ConsoleFilter(), new ConsoleViewState());
        var (_, second) = AddContent(fixture.Store, "second");
        fixture.Arm(Enum.Parse<LogStore.WriterStep>(step));
        fixture.Run();
        Assert.Equal(0, fixture.RemainingFailures);
        var (_, third) = AddContent(fixture.Store, "ok");
        fixture.Run();
        Assert.Equal("seed", LogText.ReadAll(Assert.Single(frozen.Entries).TextContent));
        Assert.Equal(0, first.Disposals);
        Assert.Equal(0, second.Disposals);

        fixture.Dispose();
        Assert.Equal(1, second.Disposals);
        Assert.Equal(1, third.Disposals);
        frozen.Dispose();
        Assert.Equal(0, first.Disposals);
        Assert.Contains("seed", ConsoleExportFormatter.FormatVisible(projection), StringComparison.Ordinal);
        projection.Dispose();
        fixture.Run();
        Assert.Equal(1, first.Disposals);
        Assert.Equal((0, 0L), fixture.Store.PendingUsage);
    }

    /// <summary>A Clear whose publication fails is still published as a reset of the new generation.</summary>
    [Fact]
    public void ClearPublicationFailureFinishesOldGenerationReset()
    {
        using var fixture = new FaultyStore();
        var (_, first) = AddContent(fixture.Store, "seed");
        var (_, second) = AddContent(fixture.Store, "same");
        fixture.Run();
        using var previous = fixture.Store.CaptureSnapshot();
        fixture.Store.Clear();
        fixture.Arm(LogStore.WriterStep.AfterPublicationLeases);
        fixture.Run();
        Assert.Equal(0, fixture.RemainingFailures);
        var next = fixture.Store.Add(LogLevel.Info, "app", "next");
        fixture.Run();

        using (var changes = fixture.Store.GetChangesSince(previous.Version))
        {
            Assert.True(changes.RequiresReset);
            Assert.Equal(new[] { next }, changes.AddedEntries.Select(entry => entry.EntryId));
            Assert.Empty(changes.RemovedEntryIds);
            Assert.Equal(fixture.Store.Generation, changes.Generation);
            Assert.Equal(0, changes.Snapshot.EvictedCount);
        }
        Assert.True(fixture.Store.IsCurrent(fixture.Store.Generation));
        Assert.Equal("seed", LogText.ReadAll(previous.Entries[0].TextContent));
        Assert.Equal(0, first.Disposals);
        previous.Dispose();
        fixture.Run();
        Assert.Equal(1, first.Disposals);
        Assert.Equal(1, second.Disposals);
    }

    private static (long Id, TestContent Content) AddContent(LogStore store, string text)
    {
        TestContent? owned = new(text, text.Length);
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

    // The test runs each writer turn itself. Only the scheduler queue crosses threads.
    private sealed class FaultyStore : IDisposable
    {
        private readonly ConcurrentQueue<Action> _callbacks = new();
        private LogStore.WriterStep _step;
        private int _failures;
        private bool _disposed;

        internal FaultyStore(int entries = 8, long characters = 100)
            => Store = new LogStore(entries, characters, 100, LogStoreTests.FixedClock(), _callbacks.Enqueue,
                LogText.Fingerprint, Fail);

        internal LogStore Store { get; }
        internal int RemainingFailures => _failures;

        internal void Arm(LogStore.WriterStep step, int failures = 1)
        {
            _step = step;
            _failures = failures;
        }

        // Runs one scheduled writer turn. A failed turn schedules another only while work remains queued.
        internal void Run() => Take(_callbacks)();

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _failures = 0;
            Store.Dispose();
            Run();
        }

        private void Fail(LogStore.WriterStep step)
        {
            if (step != _step || _failures == 0) return;
            _failures--;
            throw new InvalidOperationException("Injected writer failure.");
        }
    }
}
