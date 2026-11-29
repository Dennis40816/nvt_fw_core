// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Concurrent;
using Nvt.Core.Lifecycle;
using Nvt.Core.TestSupport;
using Xunit;

namespace Nvt.Core.Tests.Lifecycle;

public sealed class RefreshFailureContractTests
{
    [Fact]
    public async Task ConcurrentRequestCoalescesWhileSchedulingIsInProgress()
    {
        var entered = new SignalWait("scheduler entered");
        var release = new SignalWait("release scheduler");
        var callbacks = new ConcurrentQueue<Action>();
        int refreshCount = 0;
        var refresh = new CoalescedRefresh(callback =>
        {
            callbacks.Enqueue(callback);
            entered.Set();
            TaskBlock.UntilComplete(release.WaitAsync(TestContext.Current.CancellationToken));
        }, () => refreshCount++);
        Task first = Task.Run(refresh.Request, TestContext.Current.CancellationToken);
        try
        {
            await entered.WaitAsync(TestContext.Current.CancellationToken);

            await SignalWait.WaitAsync(Task.Run(refresh.Request, TestContext.Current.CancellationToken),
                "concurrent request", cancellationToken: TestContext.Current.CancellationToken);

            Assert.Single(callbacks);
            Assert.Equal(0, refreshCount);
        }
        finally
        {
            release.Set();
            await SignalWait.WaitAsync(first, "scheduler exited", cancellationToken: TestContext.Current.CancellationToken);
        }

        Assert.Single(callbacks)();
        Assert.Equal(1, refreshCount);
    }

    [Fact]
    public void RefreshFailureDoesNotLoseTheNextRequest()
    {
        var callbacks = new Queue<Action>();
        var failure = new InvalidOperationException("Refresh failed.");
        int attempts = 0;
        var refresh = new CoalescedRefresh(callbacks.Enqueue, () =>
        {
            attempts++;
            throw failure;
        });
        refresh.Request();

        Assert.Same(failure, Assert.Throws<InvalidOperationException>(callbacks.Dequeue()));
        refresh.Request();

        Assert.Same(failure, Assert.Throws<InvalidOperationException>(Assert.Single(callbacks)));
        Assert.Equal(2, attempts);
    }
}
