// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Launcher.Activation;
using Nvt.Core.Launcher.Contracts;
using Nvt.Core.Launcher.Coordination;
using Nvt.Core.Launcher.Persistence;
using Nvt.Core.Tests.Launcher.Contracts;
using Nvt.Core.Tests.Launcher.Repository;
using Xunit;
using static Nvt.Core.Tests.Launcher.Activation.ActivationFixture;
using Mutations = Nvt.Core.Tests.Launcher.Coordination.ManagedMutationTestSupport;

namespace Nvt.Core.Tests.Launcher.Coordination;

/// <summary>Exercises the launcher journal through the public fence and deletion coordinator.</summary>
public sealed class JsonLauncherMutationFenceTests
{
    /// <summary>A missing journal permits ordinary mutation but does not establish a fallback owner.</summary>
    [Theory]
    [InlineData(LauncherBootstrapStateLoadIssue.Missing, LauncherMutationFenceIssue.None, LauncherMutationFenceIssue.Invalid)]
    [InlineData(LauncherBootstrapStateLoadIssue.Invalid, LauncherMutationFenceIssue.Invalid, LauncherMutationFenceIssue.Invalid)]
    [InlineData(LauncherBootstrapStateLoadIssue.Unavailable, LauncherMutationFenceIssue.Unavailable, LauncherMutationFenceIssue.Unavailable)]
    public async Task JournalReadIssuesNeverAuthorizeRetirement(
        LauncherBootstrapStateLoadIssue issue, LauncherMutationFenceIssue load, LauncherMutationFenceIssue retirement)
    {
        var store = new SelfTestLauncherStore { Initial = new(null, issue) };
        var fence = new JsonLauncherMutationFence(store);

        LauncherMutationProtection protection = await fence.LoadAsync(TestContext.Current.CancellationToken);
        LauncherMutationFenceIssue result = await fence.RetireLastKnownGoodOwnerAsync(
            Admission(Older), TestContext.Current.CancellationToken);

        Assert.Equal(load, protection.Issue);
        Assert.Equal(load == LauncherMutationFenceIssue.None, protection.IsClear);
        Assert.Equal(retirement, result);
        Assert.Equal(0, store.Writes);
    }

    /// <summary>Every pending owner is protected in journal order.</summary>
    [Fact]
    public async Task PendingOwnersFollowJournalOrderAndBlockRetirement()
    {
        LauncherBootstrapState state = LauncherState((int)LauncherActivationPhase.Requested);
        var store = new SelfTestLauncherStore { Initial = new(state, LauncherBootstrapStateLoadIssue.None) };
        var fence = new JsonLauncherMutationFence(store);

        LauncherMutationProtection protection = await fence.LoadAsync(TestContext.Current.CancellationToken);

        Assert.True(protection.HasPendingActivation);
        Assert.Equal(Admission(Active), protection.ActiveOwner);
        Assert.Equal(Admission(Older), protection.LastKnownGoodOwner);
        Assert.Equal([Admission(Candidate), Admission(Active), Admission(Older)], protection.PendingOwners);
        Assert.Equal(LauncherMutationFenceIssue.Invalid,
            await fence.RetireLastKnownGoodOwnerAsync(Admission(Older), TestContext.Current.CancellationToken));
        Assert.Equal(0, store.Writes);
    }

    /// <summary>The candidate and previous active launcher share one admission on an active launch.</summary>
    [Fact]
    public async Task ActiveLaunchListsTheCandidateOwnerOnlyOnce()
    {
        LauncherBootstrapState state = LauncherState((int)LauncherActivationPhase.ActiveLaunchRecorded);
        var store = new SelfTestLauncherStore { Initial = new(state, LauncherBootstrapStateLoadIssue.None) };

        LauncherMutationProtection protection = await new JsonLauncherMutationFence(store).LoadAsync(TestContext.Current.CancellationToken);

        Assert.Equal([Admission(Active), Admission(Older)], protection.PendingOwners);
    }

    /// <summary>A new admission for the same version invalidates an earlier retirement decision.</summary>
    [Fact]
    public async Task RetirementRechecksTheExactFallbackOwner()
    {
        ManagedLauncherIdentity replacement = ContractFixture.CreateIdentity(Older, "replacement");
        LauncherBootstrapState changed = LauncherBootstrapState.Create(Root, CreateLauncher(Active), replacement, null, null);
        var store = new SelfTestLauncherStore
        {
            Initial = new(LauncherState(), LauncherBootstrapStateLoadIssue.None),
            Terminal = new(changed, LauncherBootstrapStateLoadIssue.None),
        };
        var fence = new JsonLauncherMutationFence(store);
        LauncherMutationProtection protection = await fence.LoadAsync(TestContext.Current.CancellationToken);

        LauncherMutationFenceIssue issue = await fence.RetireLastKnownGoodOwnerAsync(
            protection.LastKnownGoodOwner!, TestContext.Current.CancellationToken);

        Assert.Equal(LauncherMutationFenceIssue.Invalid, issue);
        Assert.Equal(0, store.Writes);
    }

    /// <summary>Only the rollback identity changes when the retirement commits.</summary>
    [Fact]
    public async Task RetirementPreservesFailedLauncherAndCannotRetireTheActiveOwner()
    {
        using var app = new Mutations.MemoryStateStore(State());
        LauncherBootstrapState journal = Journal();
        var launcher = new CoordinationLauncherStateStore(app, journal);
        var fence = new JsonLauncherMutationFence(launcher);
        using VersionManagerWriteLeaseResult lease = await app.TryAcquireWriteLeaseAsync(
            TimeSpan.Zero, TestContext.Current.CancellationToken);
        Assert.True(lease.IsAcquired);

        LauncherMutationFenceIssue issue = await fence.RetireLastKnownGoodOwnerAsync(
            Admission(Older), TestContext.Current.CancellationToken);

        Assert.Equal(LauncherMutationFenceIssue.None, issue);
        LauncherBootstrapState saved = Assert.IsType<LauncherBootstrapState>(launcher.State);
        Assert.Equal(Root, saved.ManagedRootIdentity);
        Assert.Equal(journal.Active, saved.Active);
        Assert.Equal(saved.Active, saved.LastKnownGood);
        Assert.Equal(journal.Failed, saved.Failed);
        Assert.Null(saved.Pending);
        Assert.Equal(LauncherMutationFenceIssue.Invalid,
            await fence.RetireLastKnownGoodOwnerAsync(Admission(Active), TestContext.Current.CancellationToken));
        Assert.Equal(1, launcher.SaveCount);
    }

    /// <summary>A failed journal write leaves the original rollback owner in place.</summary>
    [Fact]
    public async Task FailedJournalWriteReportsUnavailable()
    {
        using var app = new Mutations.MemoryStateStore(State());
        LauncherBootstrapState journal = Journal();
        var launcher = new CoordinationLauncherStateStore(app, journal) { FailOnSave = 1 };
        var fence = new JsonLauncherMutationFence(launcher);
        using VersionManagerWriteLeaseResult lease = await app.TryAcquireWriteLeaseAsync(
            TimeSpan.Zero, TestContext.Current.CancellationToken);
        Assert.True(lease.IsAcquired);

        LauncherMutationFenceIssue issue = await fence.RetireLastKnownGoodOwnerAsync(
            Admission(Older), TestContext.Current.CancellationToken);

        Assert.Equal(LauncherMutationFenceIssue.Unavailable, issue);
        Assert.Equal(journal.LastKnownGood, launcher.State!.LastKnownGood);
    }

    /// <summary>The coordinator cannot prepare or execute deletion before a successful retirement.</summary>
    [Fact]
    public async Task FailedRetirementStopsDeletionBeforeTheApplicationJournal()
    {
        VersionManagerState initial = State();
        using var app = new Mutations.MemoryStateStore(initial);
        LauncherBootstrapState journal = Journal();
        var launcher = new CoordinationLauncherStateStore(app, journal) { FailOnSave = 1 };
        var repository = new Mutations.TransactionRepository(initial.Admissions);
        using ManagedMutationCoordinator coordinator = ManagedMutationTestFactory.Create(
            Root, app, new Mutations.FixedPackageSelection(Mutations.Catalog("1.0.2")), repository, new JsonLauncherMutationFence(launcher));

        VersionDeleteOperationResult result = await coordinator.DeleteAsync(Older, true, TestContext.Current.CancellationToken);

        Assert.Equal(VersionDeleteOperationIssue.StateUnavailable, result.OperationIssue);
        Assert.Equal(1, launcher.SaveCount);
        Assert.Equal(journal.LastKnownGood, launcher.State!.LastKnownGood);
        Assert.Equal(0, app.SaveCount);
        Assert.Equal(0, repository.DeleteCalls);
    }

    private static LauncherBootstrapState Journal()
    {
        static ManagedLauncherIdentity Identity(ManagedAppVersion version)
        {
            return ContractFixture.CreateIdentity(version, Admission(version).AdmissionIdentity,
                executableRelativePath: CoordinationFixture.Product.LauncherExecutableRelativePath, descriptor: CoordinationFixture.Product);
        }

        return LauncherBootstrapState.Create(Root, Identity(Active), Identity(Older), null, Identity(Candidate));
    }
}
