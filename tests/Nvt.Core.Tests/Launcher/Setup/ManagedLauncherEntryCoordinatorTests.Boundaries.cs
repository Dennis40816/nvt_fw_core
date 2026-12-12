// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Launcher.Activation;
using Nvt.Core.Launcher.Setup;
using Nvt.Core.Launcher.Transport;
using Nvt.Core.TestSupport;
using Xunit;

namespace Nvt.Core.Tests.Launcher.Setup;

public sealed partial class ManagedLauncherEntryCoordinatorTests
{
    /// <summary>The cancellation decision and remaining budget share one clock sample.</summary>
    [Fact]
    public async Task PreAdmissionDecisionSamplesClockOnce()
    {
        string root = Root("single-admission-sample");
        // Guard: the awaited handoff callbacks and timestamp callback serialize these observations.
        int? admissionReads = null;
        int? readsAtAdmission = null;
        var time = new ManualTimeProvider(DateTimeOffset.UnixEpoch)
        {
            TimestampRead = () =>
            {
                if (admissionReads is { } count)
                {
                    admissionReads = count + 1;
                }
            },
        };
        using var handoff = new RecordingBootstrapHandoff(ImmutableBootstrapCompletionOutcome.Ready)
        {
            StartAction = () => admissionReads = 0,
            AdmissionAction = () => { readsAtAdmission = admissionReads; admissionReads = null; },
        };
        ManagedLauncherEntryCoordinator coordinator = Create(root, new EntryStateStore(BoundState(root)),
            new RecordingRootProbe(ManagedInstallationRootStatus.Present), handoff, timeProvider: time);

        ManagedLauncherEntryResult result = await coordinator.RunAsync(TestContext.Current.CancellationToken);

        Assert.Equal(ManagedLauncherEntryOutcome.LaunchInstalled, result.Outcome);
        Assert.Equal(1, readsAtAdmission);
    }

    /// <summary>Only Bootstrap admission can consume its cleanup reserve, even after a slow local read.</summary>
    [Theory]
    [InlineData(60_499, ManagedLauncherEntryOutcome.HealthUnavailable, 1)]
    [InlineData(60_500, ManagedLauncherEntryOutcome.TerminationUnconfirmed, 0)]
    [InlineData(60_501, ManagedLauncherEntryOutcome.TerminationUnconfirmed, 0)]
    public async Task CleanupUsesExactFiveHundredMillisecondReserve(
        int milliseconds, ManagedLauncherEntryOutcome expected, int completionWaits)
    {
        string root = Root("cleanup-boundary");
        var time = new ManualTimeProvider(DateTimeOffset.UnixEpoch);
        using var handoff = new RecordingBootstrapHandoff(ImmutableBootstrapCompletionOutcome.Unavailable)
        {
            AdmissionAction = () => time.Advance(TimeSpan.FromMilliseconds(milliseconds)),
        };
        ManagedLauncherEntryCoordinator coordinator = Create(root, new EntryStateStore(BoundState(root)),
            new AdvancingRootProbe(time, TimeSpan.FromMinutes(1)), handoff, timeProvider: time);

        ManagedLauncherEntryResult result = await coordinator.RunAsync(TestContext.Current.CancellationToken);

        Assert.Equal(expected, result.Outcome);
        Assert.Equal(completionWaits, handoff.CompletionWaitCount);
    }

    /// <summary>Frozen entry normalization accepts relative defaults; plan admission has a separate absolute-root guard.</summary>
    [Theory]
    [InlineData(".")]
    [InlineData("relative-default")]
    public async Task RelativeDefaultRootIsNormalizedBeforeObservation(string root)
    {
        var roots = new RecordingRootProbe(ManagedInstallationRootStatus.Absent);
        using var handoff = new RecordingBootstrapHandoff(ImmutableBootstrapCompletionOutcome.Ready);
        ManagedLauncherEntryCoordinator coordinator = Create(root, new EntryStateStore(state: null), roots, handoff);

        ManagedLauncherEntryResult result = await coordinator.RunAsync(TestContext.Current.CancellationToken);

        Assert.Equal(ManagedLauncherEntryOutcome.SetupRequired, result.Outcome);
        Assert.Equal(ManagedRootPathIdentity.Normalize(root), result.ManagedRoot);
        Assert.True(Path.IsPathFullyQualified(Assert.IsType<string>(result.ManagedRoot)));
        Assert.Equal(1, roots.ObserveCount);
        Assert.Equal(0, handoff.StartCount);
    }

    private sealed class AdvancingRootProbe(ManualTimeProvider time, TimeSpan elapsed) : IManagedInstallationRootProbe
    {
        public ValueTask<ManagedInstallationRootObservation> ObserveAsync(string managedRoot,
            CancellationToken cancellationToken)
        {
            time.Advance(elapsed);
            return ValueTask.FromResult(new ManagedInstallationRootObservation(ManagedInstallationRootStatus.Present));
        }
    }
}
