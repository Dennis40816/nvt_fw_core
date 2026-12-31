// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;
using Nvt.Core.Launcher.Activation;
using Nvt.Core.Launcher.Contracts;
using Nvt.Core.Launcher.Coordination;
using Nvt.Core.Launcher.Persistence;
using Nvt.Core.Launcher.Repository;
using Nvt.Core.Tests.Launcher.Repository;
using Xunit;
using TestFiles = Nvt.Core.TestSupport.TestFiles;

namespace Nvt.Core.Tests.Launcher.Coordination;

public sealed partial class ManagedActivationCoordinatorTests
{
    /// <summary>Active, requested and recorded rollback starts each prove the selected tree once under custody.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData(VersionActivationPhase.Requested)]
    [InlineData(VersionActivationPhase.RollbackLaunchRecorded)]
    public async Task ApplicationStartVerifiesSelectedPayloadOnce(VersionActivationPhase? phase)
    {
        RepositoryFixture.RequireWindows();
        using var fixture = new RepositoryFixture();
        var selected = await fixture.SeedInstalledAsync();
        var process = new FakeProcess(ManagedProcessStartOutcome.Ready);
        var state = VersionManagerState.Create(null, selected.Version, selected.Version, [selected],
            null, null, false, managedRootIdentity: fixture.ManagedRoot);
        if (phase == VersionActivationPhase.Requested)
        {
            state = RequestActivation(fixture, Admission("0.10.5"), selected);
        }
        else if (phase == VersionActivationPhase.RollbackLaunchRecorded)
        {
            var failed = Admission("0.10.7");
            var requested = RequestActivation(fixture, selected, failed);
            state = VersionActivationPolicy.RecordRollbackLaunch(
                VersionActivationPolicy.RecordCandidateLaunch(requested), failed.Version).State;
            process.LifetimeStatuses.Enqueue(ManagedProcessLifetimeStatus.Exited);
        }
        using var store = new CoordinationStateStore(state);
        var coordinator = new ManagedActivationCoordinator(fixture.ManagedRoot, store, fixture.Repository, process);
        string payload = fixture.InstalledPath("reference/nested/data.bin");
        int unprotectedReads = 0;
        fixture.Package.Policy.BeforeProjection = () =>
        {
            try
            {
                using var writer = new FileStream(payload, FileMode.Open, FileAccess.Write, FileShare.Read);
                unprotectedReads++;
            }
            catch (IOException exception) when (FileSystemVersionManagerWriteLease.IsSharingViolation(exception)) { }
        };

        var result = await coordinator.RunAsync(TestContext.Current.CancellationToken);

        Assert.Equal(phase == VersionActivationPhase.RollbackLaunchRecorded
            ? ManagedLauncherOutcome.RolledBack : ManagedLauncherOutcome.Ready, result.Outcome);
        Assert.Equal(selected.Version.ToString(), Assert.Single(process.Starts));
        Assert.Equal((1, 0), (fixture.Package.Policy.Calls, unprotectedReads));
    }

    /// <summary>Incomplete inventory must release the selected files without journaling or launching.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FailedEnumerationAfterPayloadVerificationReleasesTarget(bool cancel)
    {
        RepositoryFixture.RequireWindows();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        string? readme = null;
        using var fixture = new RepositoryFixture(operations: new RepositoryOperations
        {
            EnumerateDirectories = root =>
            {
                var blocked = Assert.Throws<IOException>(() => TestFiles.WriteAllBytes(readme!, [1], FileShare.Read));
                Assert.True(FileSystemVersionManagerWriteLease.IsSharingViolation(blocked));
                if (!cancel) { throw new IOException("Inventory unavailable."); }
                cancellation.Cancel();
                return Directory.EnumerateDirectories(root);
            },
        });
        var selected = await fixture.SeedInstalledAsync();
        readme = fixture.InstalledPath("README.txt");
        using var store = new CoordinationStateStore(RequestActivation(fixture, Admission("0.10.5"), selected));
        var process = new FakeProcess(ManagedProcessStartOutcome.Ready);
        var coordinator = new ManagedActivationCoordinator(fixture.ManagedRoot, store, fixture.Repository, process);

        if (cancel)
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => coordinator.RunAsync(cancellation.Token).AsTask());
        }
        else
        {
            var result = await coordinator.RunAsync(cancellation.Token);
            Assert.Equal(ManagedLauncherOutcome.StateUnavailable, result.Outcome);
        }
        Assert.Equal(1, fixture.Package.Policy.Calls);
        Assert.Equal(0, store.SaveCount);
        Assert.Empty(process.Starts);
        using var released = new FileStream(readme, FileMode.Open, FileAccess.Write, FileShare.None);
        Assert.True(released.CanWrite);
    }

    /// <summary>An exclusive handle on the admission file keeps the candidate pending until the next run.</summary>
    [Fact]
    public Task LockedCandidateAdmissionPreservesRequestForRetry() =>
        AssertLockedCandidateRetriesAsync(FileSystemManagedVersionRepository.AdmissionFileName, FileShare.None);

    /// <summary>A byte-range lock blocks the payload hash read even though the file opens successfully.</summary>
    [Fact]
    [SupportedOSPlatform("windows")]
    public Task LockedCandidatePayloadPreservesRequestForRetry() =>
        AssertLockedCandidateRetriesAsync("reference/nested/data.bin", FileShare.Read, file => file.Lock(0, file.Length));

    /// <summary>Denied read access damages the candidate and starts only the last-known-good version.</summary>
    [Fact]
    [SupportedOSPlatform("windows")]
    public async Task DeniedCandidateAdmissionReadRollsBack()
    {
        RepositoryFixture.RequireWindows();
        using var fixture = new RepositoryFixture();
        var previous = await fixture.SeedInstalledAsync();
        var candidate = Admission("0.10.7");
        string root = Path.Combine(fixture.ManagedRoot, FileSystemManagedVersionRepository.VersionsDirectoryName,
            candidate.Version.ToString());
        Directory.CreateDirectory(root);
        var file = new FileInfo(Path.Combine(root, FileSystemManagedVersionRepository.AdmissionFileName));
        TestFiles.WriteAllBytes(file.FullName, fixture.Codec.Encode(candidate).ToArray());
        using var store = new CoordinationStateStore(RequestActivation(fixture, previous, candidate));
        var process = new FakeProcess(ManagedProcessStartOutcome.Ready);
        var coordinator = new ManagedActivationCoordinator(fixture.ManagedRoot, store, fixture.Repository, process);
        var security = file.GetAccessControl();
        using var identity = WindowsIdentity.GetCurrent();
        var deny = new FileSystemAccessRule(identity.User!, FileSystemRights.ReadData, AccessControlType.Deny);
        security.AddAccessRule(deny);
        try
        {
            file.SetAccessControl(security);
            var inventory = await fixture.InventoryAsync(candidate);
            Assert.Equal(ManagedVersionDamageReason.Unreadable, inventory.Inventory!.Find(candidate.Version)!.DamageReason);

            var result = await coordinator.RunAsync(TestContext.Current.CancellationToken);

            Assert.Equal(ManagedLauncherOutcome.RolledBack, result.Outcome);
            Assert.Equal(candidate.Version, store.State.FailedActivationVersion);
            Assert.Null(store.State.PendingActivation);
            Assert.Equal(previous.Version.ToString(), Assert.Single(process.Starts));
        }
        finally
        {
            security.RemoveAccessRuleSpecific(deny);
            file.SetAccessControl(security);
        }
    }

    private static async Task AssertLockedCandidateRetriesAsync(string relativePath, FileShare share,
        Action<FileStream>? lockRange = null)
    {
        RepositoryFixture.RequireWindows();
        using var fixture = new RepositoryFixture();
        var candidate = await fixture.SeedInstalledAsync();
        var requested = RequestActivation(fixture, Admission("0.10.5"), candidate);
        using var store = new CoordinationStateStore(requested);
        var process = new FakeProcess(ManagedProcessStartOutcome.Ready);
        var coordinator = new ManagedActivationCoordinator(fixture.ManagedRoot, store, fixture.Repository, process);

        using (var held = new FileStream(fixture.InstalledPath(relativePath), FileMode.Open, FileAccess.Read, share))
        {
            lockRange?.Invoke(held);
            var blocked = await coordinator.RunAsync(TestContext.Current.CancellationToken);

            Assert.Equal(ManagedLauncherOutcome.StateUnavailable, blocked.Outcome);
            Assert.Equal(0, store.SaveCount);
            Assert.Equal(requested.PendingActivation, store.State.PendingActivation);
            Assert.Null(store.State.FailedActivationVersion);
            Assert.Empty(process.Starts);
        }

        var retry = await coordinator.RunAsync(TestContext.Current.CancellationToken);

        Assert.Equal(ManagedLauncherOutcome.Ready, retry.Outcome);
        Assert.Equal(candidate.Version, store.State.ActiveVersion);
        Assert.Null(store.State.PendingActivation);
        Assert.Equal(candidate.Version.ToString(), Assert.Single(process.Starts));
    }

    private static VersionManagerState RequestActivation(RepositoryFixture fixture,
        ManagedVersionAdmission previous, ManagedVersionAdmission candidate)
    {
        var initial = VersionManagerState.Create(null, previous.Version, previous.Version, [previous, candidate],
            null, null, false, managedRootIdentity: fixture.ManagedRoot);
        return VersionActivationPolicy.BeginActivation(initial, candidate.Version);
    }

    /// <summary>An executable lease failure starts nothing and does not create a durable launch tombstone.</summary>
    [Fact]
    public async Task ExecutableLeaseFailureOccursBeforeLaunchJournalWrite()
    {
        VersionManagerState original = State();
        var store = new FakeStateStore(original);
        var process = new FakeProcess(ManagedProcessStartOutcome.Ready);
        var repository = new HealthyRepository
        {
            LaunchLeaseIssue = ManagedExecutableLaunchIssue.Unavailable,
        };

        ManagedLauncherResult result = await new ManagedActivationCoordinator(
            "managed",
            store,
            repository,
            process).RunAsync(TestContext.Current.CancellationToken);

        Assert.Equal(ManagedLauncherOutcome.StateUnavailable, result.Outcome);
        Assert.Empty(process.Starts);
        Assert.Same(original, store.State);
    }
}
