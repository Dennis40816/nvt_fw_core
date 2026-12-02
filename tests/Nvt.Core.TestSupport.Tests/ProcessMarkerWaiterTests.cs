// Copyright (c) 2026 Dennis Liu
// SPDX-License-Identifier: MIT

using System.Text;
using Xunit;

namespace Nvt.Core.TestSupport.Tests;

/// <summary>Pins the process marker wait.</summary>
public sealed class ProcessMarkerWaiterTests
{
    /// <summary>A marker that holds a number returns that process identifier.</summary>
    [Fact]
    public async Task WaitReturnsTheIdentifierInTheMarker()
    {
        using var workspace = TestWorkspace.Create();
        string marker = workspace.GetPath("process.marker");
        TestFiles.WriteAllBytes(marker, Encoding.UTF8.GetBytes("1234"));

        Assert.Equal(1234, await ProcessMarkerWaiter.WaitAsync(marker, TestContext.Current.CancellationToken));
    }

    /// <summary>Cancellation ends the wait for a marker that never appears.</summary>
    [Fact]
    public async Task WaitHonorsCancellation()
    {
        using var workspace = TestWorkspace.Create();
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => ProcessMarkerWaiter.WaitAsync(workspace.GetPath("missing.marker"), cancellation.Token));
    }
}
