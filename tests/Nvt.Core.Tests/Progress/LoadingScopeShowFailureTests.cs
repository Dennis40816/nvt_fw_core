// Copyright (c) 2026 Dennis Liu
// SPDX-License-Identifier: MIT

using Nvt.Core.Progress;
using Xunit;

namespace Nvt.Core.Tests.Progress;

/// <summary>A show callback that throws must not leave a scope open.</summary>
public sealed class LoadingScopeShowFailureTests
{
    /// <summary>After a failed begin there is no scope to end, and the next scope shows and hides.</summary>
    [Fact]
    public async Task ThrowingShowCallbackLeavesNoOpenScope()
    {
        var states = new List<bool>();
        var coordinator = new LoadingScopeCoordinator(static () => Task.CompletedTask, TimeSpan.Zero);

        var failure = Assert.Throws<InvalidOperationException>(() => coordinator.Begin(
            static _ => throw new InvalidOperationException("Synthetic show failure.")));
        Assert.Equal("Synthetic show failure.", failure.Message);

        await coordinator.EndAsync(states.Add);
        Assert.Empty(states);

        coordinator.Begin(states.Add);
        await coordinator.EndAsync(states.Add);
        Assert.Equal([true, false], states);
    }

    /// <summary>A show callback that fails inside a run skips the action, and the next run shows and hides.</summary>
    [Fact]
    public async Task RunAsyncAfterAThrowingShowCallbackShowsAndHidesAgain()
    {
        var states = new List<bool>();
        var actions = 0;
        var coordinator = new LoadingScopeCoordinator(static () => Task.CompletedTask, TimeSpan.Zero);
        Task CountAsync()
        {
            actions++;
            return Task.CompletedTask;
        }

        await Assert.ThrowsAsync<InvalidOperationException>(() => coordinator.RunAsync(
            CountAsync, static _ => throw new InvalidOperationException("Synthetic show failure.")));
        Assert.Equal(0, actions);

        await coordinator.RunAsync(CountAsync, states.Add);
        Assert.Equal(1, actions);
        Assert.Equal([true, false], states);
    }
}
