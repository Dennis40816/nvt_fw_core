// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Launcher.Activation;
using Nvt.Core.Launcher.Contracts;
using Nvt.Core.Launcher.Coordination;
using Nvt.Core.Launcher.Integration;
using Nvt.Core.Launcher.Persistence;
using Nvt.Core.Tests.Launcher.Integration;
using Xunit;
using static Nvt.Core.Tests.Launcher.Integration.VersionManagementExperienceTestSupport;

namespace Nvt.Core.Tests.Launcher.Coordination;

/// <summary>Guards managed-child startup qualification and state reload behavior.</summary>
public sealed class ManagedApplicationStartupCoordinatorTests
{
    /// <summary>READY precedes the durable reload and only a reported writable start waits for the writer.</summary>
    [Theory]
    [InlineData(ApplicationReadySignalOutcome.NotInherited, false)]
    [InlineData(ApplicationReadySignalOutcome.InvalidInheritedContext, false)]
    [InlineData(ApplicationReadySignalOutcome.WriteFailed, false)]
    [InlineData(ApplicationReadySignalOutcome.Reported, false)]
    [InlineData(ApplicationReadySignalOutcome.NotInherited, true)]
    [InlineData(ApplicationReadySignalOutcome.InvalidInheritedContext, true)]
    [InlineData(ApplicationReadySignalOutcome.WriteFailed, true)]
    [InlineData(ApplicationReadySignalOutcome.Reported, true)]
    public async Task ReadyPrecedesFullVersionInitialization(ApplicationReadySignalOutcome outcome, bool readOnly)
    {
        var version = ManagedAppVersion.Parse("0.10.6");
        using var store = new StartupStore(State([Admission("0.10.6")], "0.10.6", "0.10.6", "durable"));
        using var experience = VersionManagementExperienceTestFactory.Create(version, "managed-root", store,
            new FixedCatalogSource(Catalog("0.10.7")), new HealthyRepository());
        VersionManagementSnapshot prior = await experience.CheckAsync(true, TestContext.Current.CancellationToken);
        Assert.NotNull(prior.VerifiedCandidate);
        Assert.True(prior.ShouldPromptForUpdate);
        var signal = new FixedReadySignal(outcome);
        store.BeforeAcquire = store.BeforeLoad = () => Assert.Equal(1, signal.ReportCount);
        int writers = store.WriteLeaseCount;
        int loads = store.LoadCount;
        var coordinator = new ManagedApplicationStartupCoordinator(version, signal, experience);

        ManagedApplicationStartupResult result = await coordinator.CompleteStartupAsync(
            TestContext.Current.CancellationToken, readOnly);

        Assert.Equal(version, signal.ReportedVersion);
        Assert.Equal(1, signal.ReportCount);
        Assert.Equal(loads + 1, store.LoadCount);
        Assert.Equal(writers + (readOnly ? 0 : 1), store.WriteLeaseCount);
        if (!readOnly)
        {
            Assert.Equal(outcome == ApplicationReadySignalOutcome.Reported
                ? LauncherBootstrapCoordinator.StartupWriterLeaseTimeout : TimeSpan.Zero, store.WaitTimeout);
        }
        Assert.Equal(outcome, result.ReadySignalOutcome);
        Assert.Equal(prior with { Inventory = result.Snapshot.Inventory }, result.Snapshot);
    }

    private sealed class StartupStore(VersionManagerState state) : MemoryStateStore(state)
    {
        // The test reads the timeout after the startup operation completes.
        internal TimeSpan WaitTimeout { get; private set; }

        public override ValueTask<VersionManagerWriteLeaseResult> TryAcquireWriteLeaseAsync(
            TimeSpan waitTimeout, CancellationToken cancellationToken)
        {
            WaitTimeout = waitTimeout;
            return base.TryAcquireWriteLeaseAsync(waitTimeout, cancellationToken);
        }
    }

    private sealed class FixedReadySignal(ApplicationReadySignalOutcome outcome)
        : IApplicationReadySignal
    {
        internal ManagedAppVersion? ReportedVersion { get; private set; }
        internal int ReportCount { get; private set; }

        public ValueTask<ApplicationReadySignalOutcome> ReportReadyAsync(
            ManagedAppVersion version,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ReportedVersion = version;
            ReportCount++;
            return ValueTask.FromResult(outcome);
        }
    }
}
