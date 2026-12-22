// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Diagnostics;
using System.IO.Pipes;
using Nvt.Core.Launcher.Transport;
using Nvt.Core.TestSupport;
using Xunit;

namespace Nvt.Core.Tests.Launcher.Transport;

/// <summary>Covers admission when the bootstrap start fails or its start gate is aborted.</summary>
public sealed partial class ImmutableBootstrapProcessLaunchTests
{
    /// <summary>A missing or failed process receipt retains the start failure and confirms cleanup.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MissingOrFailedBootstrapStartPreservesLaunchFailureAsync(bool fails)
    {
        RequireWindows();
        using var workspace = TestWorkspace.Create();
        using var pipe = new AnonymousPipeServerStream(PipeDirection.In, HandleInheritability.None);
        using var gate = new BootstrapStartAuthorization(TransportFixture.Names);
        using ManagedProcessLifetimeLease lifetime = Acquire(workspace.GetPath("bootstrap-state.json"));
        Task<Process?> start = fails
            ? Task.FromException<Process?>(new IOException("Bootstrap start failed."))
            : Task.FromResult<Process?>(null);
        using var receipt = new ImmutableBootstrapProcessLaunch(start, pipe, gate, lifetime,
            ManagedProcessTermination.Instance, TimeSpan.FromMilliseconds(500));
        await using var launch = new BootstrapLaunchTestScope(receipt);

        ImmutableBootstrapAdmissionResult result = await launch.WaitForAdmissionAsync(
            TransportFixture.StartupBudget, TestContext.Current.CancellationToken);

        Assert.Equal(ImmutableBootstrapAdmissionOutcome.LaunchFailed, result.Outcome);
        Assert.Null(result.ExitCode);
        Assert.Equal(ImmutableBootstrapExitIssue.StartFailed, result.ExitIssue);
        Assert.True(result.HasValidShape);
    }

    /// <summary>An aborted start gate rejects admission and terminates the process receipt.</summary>
    [Fact]
    public async Task AbortedBootstrapStartGateTerminatesStartedProcessAsync()
    {
        RequireWindows();
        using var workspace = TestWorkspace.Create();
        using Process process = StartSilentProbe(workspace.RootPath);
        int processId = process.Id;
        using var pipe = new AnonymousPipeServerStream(PipeDirection.In, HandleInheritability.None);
        using var gate = new BootstrapStartAuthorization(TransportFixture.Names);
        using ManagedProcessLifetimeLease lifetime = Acquire(workspace.GetPath("bootstrap-state.json"));
        Assert.True(gate.TryAbort());
        using var receipt = new ImmutableBootstrapProcessLaunch(Task.FromResult<Process?>(process), pipe, gate, lifetime,
            ManagedProcessTermination.Instance, TimeSpan.FromMilliseconds(500));
        await using var launch = new BootstrapLaunchTestScope(receipt);

        ImmutableBootstrapAdmissionResult result = await launch.WaitForAdmissionAsync(
            TransportFixture.StartupBudget, TestContext.Current.CancellationToken);

        Assert.Equal(ImmutableBootstrapAdmissionOutcome.HealthUnavailable, result.Outcome);
        Assert.Null(result.ExitCode);
        Assert.Equal(ImmutableBootstrapExitIssue.None, result.ExitIssue);
        Assert.True(result.HasValidShape);
        AssertProcessExited(processId);
    }
}
