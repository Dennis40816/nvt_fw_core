// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Launcher.Activation;
using Nvt.Core.Launcher.Contracts;
using Xunit;
using static Nvt.Core.Tests.Launcher.Activation.ActivationFixture;

namespace Nvt.Core.Tests.Launcher.Activation;

/// <summary>Exercises first activation recovery and admission snapshot ownership.</summary>
public sealed class ActivationRecoveryBoundaryTests
{
    /// <summary>A failed first candidate cannot become active when no previous version exists.</summary>
    [Fact]
    public void FirstCandidateFailureLeavesNoActiveVersion()
    {
        VersionManagerState initial = VersionManagerState.Create(Source, null, null,
            [Admission(Candidate)], null, null, false, managedRootIdentity: Root);
        VersionManagerState launched = VersionActivationPolicy.RecordCandidateLaunch(
            VersionActivationPolicy.BeginActivation(initial, Candidate));

        ActivationRecoveryDecision failed = VersionActivationPolicy.FailActivation(launched, Candidate);

        Assert.Null(failed.RollbackVersion);
        Assert.Null(failed.State.ActiveVersion);
        Assert.Null(failed.State.LastKnownGoodVersion);
        Assert.Null(failed.State.PendingActivation);
        Assert.Equal(Candidate, failed.State.FailedActivationVersion);
    }

    /// <summary>A first launcher failure leaves the same candidate eligible for an explicit retry.</summary>
    [Fact]
    public void FailedFirstLauncherCanBeRequestedAgain()
    {
        ManagedLauncherIdentity candidate = CreateLauncher(Candidate);
        LauncherBootstrapState empty = LauncherBootstrapState.Create(Root, null, null, null, null);
        LauncherBootstrapState failed = empty.Begin(candidate).RecordCandidateLaunch().FailCandidate();

        LauncherBootstrapState retry = failed.Begin(candidate);

        Assert.Equal(candidate, retry.Pending?.Candidate);
        Assert.Equal(LauncherActivationPhase.Requested, retry.Pending?.Phase);
        Assert.Null(retry.Pending?.PreviousActive);
        Assert.Null(retry.Pending?.PreviousLastKnownGood);
        Assert.Null(retry.Active);
        Assert.Null(retry.LastKnownGood);
    }

    /// <summary>Admissions given oldest first are stored newest first.</summary>
    [Fact]
    public void AdmissionsAreStoredNewestFirst()
    {
        VersionManagerState ascending = VersionManagerState.Create(Source, Active, Older,
            [Admission(Older), Admission(Active), Admission(Candidate)], null, null, false,
            managedRootIdentity: Root);

        Assert.Collection(ascending.Admissions,
            admission => Assert.Equal(Candidate, admission.Version),
            admission => Assert.Equal(Active, admission.Version),
            admission => Assert.Equal(Older, admission.Version));
    }
}
