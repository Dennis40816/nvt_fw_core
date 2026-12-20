// Copyright (c) 2026 Dennis Liu
// SPDX-License-Identifier: MIT

using Nvt.Core.Progress;
using Nvt.Core.TestSupport;
using Xunit;

namespace Nvt.Core.Tests.Progress;

/// <summary>What a job keeps when its terminal observer starts work, throws or has not returned.</summary>
public sealed class BackgroundJobTerminalObserverContractTests
{
    /// <summary>A terminal observer may admit another job before throwing without losing either job.</summary>
    [Fact]
    public async Task ThrowingTerminalObserverPreservesTheJobItStarted()
    {
        var service = new BackgroundJobService<string, string>();
        var releaseNext = new SignalWait("release next job");
        BackgroundJobHandle<string, string>? next = null;
        var observer = new InlineProgress<BackgroundJobSnapshot<string, string>>(update =>
        {
            if (update.Status != BackgroundJobStatus.Succeeded) return;
            next = service.Start(async (_, _) =>
            {
                await releaseNext.WaitAsync(TestContext.Current.CancellationToken);
                return "next";
            });
            throw new InvalidOperationException("Synthetic terminal observer failure.");
        });
        var first = service.Start((_, _) => Task.FromResult("first"), observer: observer);

        try
        {
            await SignalWait.WaitAsync(first.Completion, "first completion",
                cancellationToken: TestContext.Current.CancellationToken);
            Assert.Equal(BackgroundJobStatus.Succeeded, (await first.Completion).Status);
            Assert.NotNull(next);
            Assert.Equal(first.JobId + 1, next.JobId);
            Assert.Equal(next.JobId, service.Snapshot.JobId);
            Assert.Equal(BackgroundJobStatus.Running, service.Snapshot.Status);
        }
        finally
        {
            releaseNext.Set();
        }

        var completedNext = await next.Completion.WaitAsync(SignalWait.DefaultWatchdog,
            TestContext.Current.CancellationToken);
        Assert.Same(completedNext, service.Snapshot);
    }

    /// <summary>The completion task waits for the terminal observer even after the job becomes inactive.</summary>
    [Fact]
    public async Task CompletionWaitsForTerminalObserverToReturn()
    {
        var service = new BackgroundJobService<string, string>();
        var entered = new SignalWait("terminal observer entered");
        var release = new SignalWait("release terminal observer");
        var observer = new InlineProgress<BackgroundJobSnapshot<string, string>>(update =>
        {
            if (update.Status != BackgroundJobStatus.Succeeded) return;
            entered.Set();
            TaskBlock.UntilComplete(release.WaitAsync(TestContext.Current.CancellationToken));
        });
        var handle = service.Start((_, _) => Task.FromResult("done"), observer: observer);

        try
        {
            await entered.WaitAsync(TestContext.Current.CancellationToken);
            Assert.False(service.IsActive);
            Assert.Equal(BackgroundJobStatus.Succeeded, service.Snapshot.Status);
            Assert.False(handle.Completion.IsCompleted);
        }
        finally
        {
            release.Set();
            await SignalWait.WaitAsync(handle.Completion, "completion after observer",
                cancellationToken: TestContext.Current.CancellationToken);
        }
    }

    private sealed class InlineProgress<T>(Action<T> report) : IProgress<T>
    {
        public void Report(T value) => report(value);
    }
}
