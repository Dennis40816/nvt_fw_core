// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Launcher.Setup;
using Nvt.Core.Launcher.Transport;
using Nvt.Core.TestSupport;
using Nvt.Core.Tests.Launcher.Coordination;
using Xunit;

namespace Nvt.Core.Tests.Launcher.Setup;

/// <summary>Uses manual physical time to characterize first-install budget boundaries.</summary>
public sealed class FirstInstallationBudgetTests : FirstInstallationTestSupport
{
    /// <summary>The first writer waits for release even beyond the supervision guard.</summary>
    [Fact]
    public async Task InitialWriterContentionDoesNotConsumeAdmissionTime()
    {
        ManualTimeProvider time = new(DateTimeOffset.UnixEpoch);
        using InstallHarness harness = await CreateInstallHarnessAsync(timeProvider: time);
        harness.State.LeaseOperations = VersionManagerWriteLeaseTestSupport.ContendedFor(time, TimeSpan.FromSeconds(61));

        ManagedFirstInstallationResult result = await harness.Experience.InstallAndLaunchAsync(
            harness.Plan, TestContext.Current.CancellationToken);

        Assert.Equal(ManagedFirstInstallationOutcome.Completed, result.Outcome);
        Assert.Equal(Timeout.InfiniteTimeSpan, harness.State.LeaseTimeouts[0]);
        Assert.Equal(1, harness.Materializer.Transaction.CompleteCount);
    }

    /// <summary>A lease handed back at expiry is still owned and released by Setup.</summary>
    [Fact]
    public async Task ExpiredAdmissionReleasesAcquiredBootstrapLease()
    {
        ManualTimeProvider time = new(DateTimeOffset.UnixEpoch);
        using InstallHarness harness = await CreateInstallHarnessAsync(timeProvider: time);
        harness.Materializer.Transaction.BootstrapLeaseAcquiredAction = () => time.Advance(TimeSpan.FromSeconds(60));

        ManagedFirstInstallationResult result = await harness.Experience.InstallAndLaunchAsync(
            harness.Plan, TestContext.Current.CancellationToken);

        Assert.Equal(ManagedFirstInstallationOutcome.InstalledButLaunchFailed, result.Outcome);
        Assert.Equal(new ManagedFirstInstallationLaunchFailure(
            ManagedFirstInstallationLaunchStage.BootstrapStart, ManagedFirstInstallationLaunchIssue.TimedOut),
            result.LaunchFailure);
        Assert.True(harness.Materializer.Transaction.LastBootstrapLease!.Disposed);
        Assert.Equal(0, harness.Handoff.StartCount);
        Assert.Equal(1, harness.Materializer.Transaction.RecordLaunchCount);
        Assert.Equal(0, harness.Materializer.Transaction.CompleteCount);
    }

    /// <summary>One elapsed observation keeps the mapped failure and its exit code consistent across the cutoff.</summary>
    [Theory]
    [InlineData(ImmutableBootstrapCompletionOutcome.RolledBack, 1, ImmutableBootstrapExitIssue.None,
        ManagedFirstInstallationLaunchIssue.RolledBack)]
    [InlineData(ImmutableBootstrapCompletionOutcome.Failed, 15, ImmutableBootstrapExitIssue.StartFailed,
        ManagedFirstInstallationLaunchIssue.StartFailed)]
    public async Task CompletionSamplesElapsedOnceWhenClockCrossesCutoff(
        ImmutableBootstrapCompletionOutcome outcome, int exitCode, ImmutableBootstrapExitIssue exitIssue,
        ManagedFirstInstallationLaunchIssue expectedIssue)
    {
        // The scenario installs the clock hook only when the completion receipt is returned.
        int completionReads = 0;
        Action? onRead = null;
        ManualTimeProvider time = new(DateTimeOffset.UnixEpoch) { TimestampRead = () => onRead?.Invoke() };
        using InstallHarness harness = await CreateInstallHarnessAsync(timeProvider: time);
        harness.Handoff.CompletionAction = () =>
        {
            time.Advance(ManagedLauncherEntryCoordinator.StartupHangGuard - TimeSpan.FromTicks(2));
            onRead = () =>
            {
                completionReads++;
                time.Advance(TimeSpan.FromTicks(1));
            };
        };
        harness.Handoff.CompletionOutcome = outcome;
        harness.Handoff.CompletionExitCode = exitCode;
        harness.Handoff.CompletionExitIssue = exitIssue;

        ManagedFirstInstallationResult result = await harness.Experience.InstallAndLaunchAsync(
            harness.Plan, TestContext.Current.CancellationToken);

        Assert.Equal(1, completionReads);
        Assert.Equal(ManagedFirstInstallationOutcome.InstalledButLaunchFailed, result.Outcome);
        Assert.True(result.HasValidShape);
        Assert.Equal(expectedIssue, result.LaunchFailure!.Issue);
        Assert.Equal(exitCode, result.LaunchFailure.ExitCode);
        Assert.Equal(0, harness.Materializer.Transaction.CompleteCount);
        Assert.True(harness.Handoff.LastLaunch!.Disposed);
    }

    /// <summary>The writer, state reload and marker removal share one post-READY guard.</summary>
    [Theory]
    [InlineData(6, 0, 0, ManagedFirstInstallationOutcome.Completed, 1)]
    [InlineData(60, 0, 0, ManagedFirstInstallationOutcome.RecoveryRequired, 0)]
    [InlineData(20, 20, 19, ManagedFirstInstallationOutcome.Completed, 1)]
    [InlineData(20, 40, 0, ManagedFirstInstallationOutcome.RecoveryRequired, 0)]
    [InlineData(20, 20, 20, ManagedFirstInstallationOutcome.RecoveryRequired, 0)]
    public async Task FinalizationUsesOneGuardAfterReady(
        int writerSeconds, int loadSeconds, int completeSeconds, ManagedFirstInstallationOutcome expected, int completions)
    {
        ManualTimeProvider time = new(DateTimeOffset.UnixEpoch);
        using InstallHarness harness = await CreateInstallHarnessAsync(timeProvider: time);
        harness.State.SecondLeaseAction = () =>
        {
            time.Advance(TimeSpan.FromSeconds(writerSeconds));
            harness.State.Observe = stage => time.Advance(
                stage == "state-load" ? TimeSpan.FromSeconds(loadSeconds) : TimeSpan.Zero);
        };
        harness.Materializer.Transaction.CompleteAction = () => time.Advance(TimeSpan.FromSeconds(completeSeconds));

        ManagedFirstInstallationResult result = await harness.Experience.InstallAndLaunchAsync(
            harness.Plan, TestContext.Current.CancellationToken);

        Assert.Equal(expected, result.Outcome);
        Assert.Null(result.LaunchFailure);
        Assert.Equal(expected == ManagedFirstInstallationOutcome.RecoveryRequired, result.IsRecoveryOwned);
        Assert.Equal(Timeout.InfiniteTimeSpan, harness.State.LeaseTimeouts[1]);
        Assert.Equal(1, harness.Materializer.Transaction.RecordLaunchCount);
        Assert.Equal(completions, harness.Materializer.Transaction.CompleteCount);
    }
}
