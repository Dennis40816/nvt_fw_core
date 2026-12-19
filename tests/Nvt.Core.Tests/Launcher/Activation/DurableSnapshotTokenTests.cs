// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Launcher.Activation;
using Nvt.Core.Launcher.Contracts;
using Xunit;
using static Nvt.Core.Tests.Launcher.Activation.ActivationFixture;

namespace Nvt.Core.Tests.Launcher.Activation;

/// <summary>Checks snapshot comparison across independently supplied admission collections.</summary>
public sealed class DurableSnapshotTokenTests
{
    /// <summary>Equivalent installed admissions compare equally regardless of input order.</summary>
    [Fact]
    public void AdmissionInputOrderDoesNotChangeSnapshot()
    {
        VersionManagerState.DurableSnapshotToken expected = State().CreateDurableSnapshotToken();
        VersionManagerState reordered = VersionManagerState.Create(Source, Active, Older,
            [Admission(Candidate), Admission(Active), Admission(Older)], null, null, false,
            managedRootIdentity: Root);

        bool matches = expected.Matches(reordered.CreateDurableSnapshotToken());

        Assert.True(matches);
    }

    /// <summary>Replacing an admission in the caller's array cannot rewrite an existing snapshot.</summary>
    [Fact]
    public void CallerAdmissionReplacementDoesNotChangeCapturedSnapshot()
    {
        ManagedVersionAdmission[] admissions = [Admission(Older), Admission(Active), Admission(Candidate)];
        VersionManagerState state = VersionManagerState.Create(Source, Active, Older, admissions,
            null, null, false, managedRootIdentity: Root);
        VersionManagerState.DurableSnapshotToken captured = state.CreateDurableSnapshotToken();
        VersionManagerState.DurableSnapshotToken expected = State().CreateDurableSnapshotToken();

        admissions[0] = admissions[0] with { AdmissionIdentity = "replacement-admission" };

        Assert.True(captured.Matches(expected));
    }
}
