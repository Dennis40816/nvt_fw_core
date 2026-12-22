// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Concurrent;
using System.Reflection;
using Nvt.Core.LogConsole;
using Xunit;

namespace Nvt.Core.Tests.LogConsole;

/// <summary>Admission fences derived from generation and sequence.</summary>
public sealed class AdmissionFenceTests
{
    /// <summary>The active admission total must not duplicate generation and sequence.</summary>
    [Fact]
    public void AdmissionFenceHasNoIndependentStoredCounter()
    {
        Assert.Null(typeof(LogStore).GetField("_lastAdmitted", BindingFlags.Instance | BindingFlags.NonPublic));
    }

    /// <summary>Each latest read covers mixed accepted operations while rejected calls leave its fence unchanged.</summary>
    [Fact]
    public async Task CaptureFenceCoversMixedAddsRejectionsBatchesAndClears()
    {
        using var waitCancellation = StoreRegressionSupport.CreateWaitCancellation();
        var callbacks = new ConcurrentQueue<Action>();
        using var store = new LogStore(maxPendingCharacters: 8, clock: LogStoreTests.FixedClock(), schedule: callbacks.Enqueue);
        await VerifyPublishedAsync(0, 0, []);
        Assert.Equal(1, store.Add(LogLevel.Info, "app", "first"));
        var version = await VerifyPendingAsync(0, 1, ["first"]);
        Assert.Equal(0, store.Add(LogLevel.Info, "app", "oversized"));
        Assert.Equal(version, await VerifyPublishedAsync(0, 1, ["first"]));
        Assert.True(store.AddBatch(store.Generation, [LogStoreTests.Write("two"), LogStoreTests.Write("three")]));
        await VerifyPendingAsync(0, 3, ["first", "two", "three"]);
        store.Clear();
        await VerifyPendingAsync(1, 3, []);
        store.Clear();
        await VerifyPendingAsync(2, 3, []);
        Assert.Equal(4, store.Add(LogLevel.Info, "app", "last"));
        version = await VerifyPendingAsync(2, 4, ["last"]);
        Assert.False(store.AddBatch(0, [LogStoreTests.Write("stale")]));
        Assert.Equal(version, await VerifyPublishedAsync(2, 4, ["last"]));
        Assert.True(store.AddBatch(store.Generation, []));
        Assert.Equal(version, await VerifyPublishedAsync(2, 4, ["last"]));
        Assert.Equal(2, store.RejectedCount);
        store.Dispose();
        TakeWriter()();

        Task<long> VerifyPendingAsync(long generation, long sequence, string[] messages)
        {
            var capture = store.CaptureLatestAsync(waitCancellation.Token).AsTask();
            Assert.False(capture.IsCompleted);
            TakeWriter()();
            return VerifyCaptureAsync(capture, generation, sequence, messages);
        }

        Task<long> VerifyPublishedAsync(long generation, long sequence, string[] messages)
        {
            var capture = store.CaptureLatestAsync(waitCancellation.Token).AsTask();
            return VerifyCaptureAsync(capture, generation, sequence, messages);
        }

        async Task<long> VerifyCaptureAsync(Task<LogSnapshot> capture, long generation, long sequence, string[] messages)
        {
            using var snapshot = await capture.WaitAsync(waitCancellation.Token);
            Assert.Equal(generation, snapshot.Generation);
            Assert.Equal(sequence, snapshot.LastSequence);
            Assert.Equal(messages, snapshot.Entries.Select(entry => LogText.ReadAll(entry.TextContent)));
            Assert.Equal(messages.Length, snapshot.EventCount);
            Assert.Equal(0, snapshot.EvictedCount);
            Assert.Empty(callbacks);
            return snapshot.Version;
        }

        Action TakeWriter()
        {
            Action? callback = null;
            Assert.True(StoreRegressionSupport.WaitUntil(() => callbacks.TryDequeue(out callback), waitCancellation.Token));
            return callback!;
        }
    }
}
