// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Launcher.Setup;
using Nvt.Core.Launcher.Transport;
using Xunit;

namespace Nvt.Core.Tests.Launcher.Setup;

/// <summary>Checks the Transport admission invariants used by first-install failure projection.</summary>
public sealed class FirstInstallationAdmissionInvariantTests : FirstInstallationTestSupport
{
    /// <summary>Issue-free failure fallbacks cannot describe a valid Transport receipt.</summary>
    [Theory]
    [InlineData(ImmutableBootstrapAdmissionOutcome.Busy)]
    [InlineData(ImmutableBootstrapAdmissionOutcome.RecoveryRequired)]
    [InlineData(ImmutableBootstrapAdmissionOutcome.LaunchFailed)]
    [InlineData(ImmutableBootstrapAdmissionOutcome.TerminationUnconfirmed)]
    public void AdmissionFailureWithoutTypedIssueIsUnreachable(ImmutableBootstrapAdmissionOutcome outcome)
    {
        var receipt = new ImmutableBootstrapAdmissionResult(outcome);

        Assert.False(receipt.HasValidShape);
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() =>
            FirstInstallationOutcomes.MapBootstrapAdmissionFailure(receipt));
        Assert.Equal("A valid failed Bootstrap admission requires one typed exit issue.", exception.Message);
    }

    /// <summary>Malformed issue-free receipts stop before the mapper and preserve the promoted marker.</summary>
    [Theory]
    [InlineData(ImmutableBootstrapAdmissionOutcome.Busy)]
    [InlineData(ImmutableBootstrapAdmissionOutcome.RecoveryRequired)]
    [InlineData(ImmutableBootstrapAdmissionOutcome.LaunchFailed)]
    [InlineData(ImmutableBootstrapAdmissionOutcome.TerminationUnconfirmed)]
    public async Task InstallRejectsIssueFreeAdmissionFailure(ImmutableBootstrapAdmissionOutcome outcome)
    {
        using InstallHarness harness = await CreateInstallHarnessAsync();
        harness.Handoff.AdmissionOutcome = outcome;

        ManagedFirstInstallationResult result = await harness.Experience.InstallAndLaunchAsync(
            harness.Plan, TestContext.Current.CancellationToken);

        Assert.True(result.HasValidShape);
        Assert.Equal(ManagedFirstInstallationLaunchIssue.InvalidReceipt, result.LaunchFailure!.Issue);
        Assert.Null(result.LaunchFailure.ExitCode);
        Assert.Equal(0, harness.Materializer.Transaction.CompleteCount);
        Assert.True(harness.Handoff.LastLaunch!.Disposed);
    }

    /// <summary>Each admission exit code preserves its exact first-install failure reason.</summary>
    [Theory]
    [InlineData(2, ManagedFirstInstallationLaunchIssue.Busy)]
    [InlineData(10, ManagedFirstInstallationLaunchIssue.InvalidState)]
    [InlineData(11, ManagedFirstInstallationLaunchIssue.ManagedRootMismatch)]
    [InlineData(12, ManagedFirstInstallationLaunchIssue.MutationPending)]
    [InlineData(13, ManagedFirstInstallationLaunchIssue.DamagedLauncher)]
    [InlineData(14, ManagedFirstInstallationLaunchIssue.ProtocolMismatch)]
    [InlineData(15, ManagedFirstInstallationLaunchIssue.StartFailed)]
    [InlineData(16, ManagedFirstInstallationLaunchIssue.RollbackUnavailable)]
    [InlineData(17, ManagedFirstInstallationLaunchIssue.StateChanged)]
    [InlineData(18, ManagedFirstInstallationLaunchIssue.StateUnavailable)]
    [InlineData(19, ManagedFirstInstallationLaunchIssue.TerminationUnconfirmed)]
    [InlineData(20, ManagedFirstInstallationLaunchIssue.InvalidArguments)]
    [InlineData(21, ManagedFirstInstallationLaunchIssue.InvariantViolation)]
    [InlineData(22, ManagedFirstInstallationLaunchIssue.InvalidInheritedContext)]
    [InlineData(23, ManagedFirstInstallationLaunchIssue.StartNotAuthorized)]
    [InlineData(99, ManagedFirstInstallationLaunchIssue.UndefinedFailure)]
    [InlineData(-1, ManagedFirstInstallationLaunchIssue.UnknownExit)]
    [InlineData(int.MinValue, ManagedFirstInstallationLaunchIssue.UnknownExit)]
    [InlineData(int.MaxValue, ManagedFirstInstallationLaunchIssue.UnknownExit)]
    public async Task InstallAcceptsEveryTransportAdmissionFailure(
        int exitCode, ManagedFirstInstallationLaunchIssue expectedIssue)
    {
        using InstallHarness harness = await CreateInstallHarnessAsync();
        var receipt = ImmutableBootstrapProcessLaunch.MapExitBeforeAdmission(exitCode);
        harness.Handoff.AdmissionOutcome = receipt.Outcome;
        harness.Handoff.AdmissionExitCode = receipt.ExitCode;
        harness.Handoff.AdmissionExitIssue = receipt.ExitIssue;

        ManagedFirstInstallationResult result = await harness.Experience.InstallAndLaunchAsync(
            harness.Plan, TestContext.Current.CancellationToken);

        Assert.True(receipt.HasValidShape);
        Assert.True(result.HasValidShape);
        Assert.True(result.IsRecoveryOwned);
        Assert.Equal(ManagedFirstInstallationLaunchStage.LauncherAdmission, result.LaunchFailure!.Stage);
        Assert.Equal(expectedIssue, result.LaunchFailure.Issue);
        Assert.Equal(exitCode, result.LaunchFailure.ExitCode);
        Assert.Equal(0, harness.Materializer.Transaction.CompleteCount);
        Assert.True(harness.Handoff.LastLaunch!.Disposed);
    }

    /// <summary>Only these three admission failures can omit the process exit code.</summary>
    [Theory]
    [InlineData(ImmutableBootstrapAdmissionOutcome.LaunchFailed, ImmutableBootstrapExitIssue.StartFailed,
        ManagedFirstInstallationLaunchIssue.StartFailed)]
    [InlineData(ImmutableBootstrapAdmissionOutcome.HealthUnavailable, ImmutableBootstrapExitIssue.None,
        ManagedFirstInstallationLaunchIssue.HealthUnavailable)]
    [InlineData(ImmutableBootstrapAdmissionOutcome.TerminationUnconfirmed, ImmutableBootstrapExitIssue.TerminationUnconfirmed,
        ManagedFirstInstallationLaunchIssue.TerminationUnconfirmed)]
    public async Task InstallAcceptsTransportAdmissionFailureWithoutExitCode(
        ImmutableBootstrapAdmissionOutcome outcome, ImmutableBootstrapExitIssue exitIssue,
        ManagedFirstInstallationLaunchIssue expectedIssue)
    {
        using InstallHarness harness = await CreateInstallHarnessAsync();
        var receipt = new ImmutableBootstrapAdmissionResult(outcome, ExitIssue: exitIssue);
        harness.Handoff.AdmissionOutcome = receipt.Outcome;
        harness.Handoff.AdmissionExitIssue = receipt.ExitIssue;

        ManagedFirstInstallationResult result = await harness.Experience.InstallAndLaunchAsync(
            harness.Plan, TestContext.Current.CancellationToken);

        Assert.True(receipt.HasValidShape);
        Assert.True(result.HasValidShape);
        Assert.Equal(ManagedFirstInstallationOutcome.InstalledButLaunchFailed, result.Outcome);
        Assert.Equal(expectedIssue, result.LaunchFailure!.Issue);
        Assert.Null(result.LaunchFailure.ExitCode);
        Assert.Equal(0, harness.Materializer.Transaction.CompleteCount);
    }
}
