// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Files.Windows;
using Nvt.Core.Launcher.Contracts;
using Nvt.Core.Launcher.Recovery;
using Nvt.Core.Launcher.Setup;
using Nvt.Core.TestSupport;
using Nvt.Core.Tests.Launcher.Contracts;
using Xunit;
using OpaquePayloadCapture = Nvt.Core.Tests.Launcher.Setup.PayloadCapture;

namespace Nvt.Core.Tests.Launcher.Recovery;

/// <summary>Preserves setup admission and marker custody race coverage transferred from NFC.</summary>
public sealed partial class ManagedSetupCustodyRaceTests
{
    /// <summary>A failed custody proof after reading never returns an exact transaction.</summary>
    [Fact]
    public async Task ProbeReportsChangedWhenPostReadCustodyRevalidationFails()
    {
        SetupFixture.RequireNative();
        using var fixture = new SetupFixture();
        TestFiles.WriteAllBytes(fixture.MarkerPath, fixture.Codec.Encode(fixture.Marker()).ToArray());
        var probe = new FileSystemManagedSetupRecoveryProbe(
            fixture.Codec, SetupFixture.Ceiling, SetupFixture.Ceiling,
            static (path, cancellationToken) => WindowsStablePathCustody.TryAcquireFile(
                path, cancellationToken: cancellationToken),
            _ => false);

        ManagedSetupRecoveryFact fact = await probe.ObserveAsync(
            fixture.Root, fixture.StatePath, TestContext.Current.CancellationToken);

        Assert.Equal(ManagedSetupRecoveryFactKind.Changed, fact.Kind);
        Assert.Null(fact.Transaction);
    }

    /// <summary>A held marker replacement is blocked or observed as changed without admitting the replacement.</summary>
    [Fact]
    public async Task ProbeNeverAdmitsHeldFileRemovalReplacementRaceAsExactReplacement()
    {
        SetupFixture.RequireNative();
        using var fixture = new SetupFixture();
        string markerPath = fixture.MarkerPath;
        string displacedPath = markerPath + ".displaced";
        TestFiles.WriteAllBytes(markerPath, fixture.Codec.Encode(fixture.Marker()).ToArray());
        SortedDictionary<string, string> before = await fixture.SnapshotAsync();
        bool replacementAttempted = false;
        bool replacementCommitted = false;
        var probe = new FileSystemManagedSetupRecoveryProbe(
            fixture.Codec, SetupFixture.Ceiling, SetupFixture.Ceiling,
            (path, cancellationToken) => WindowsStablePathCustody.TryAcquireFile(
                path,
                stage =>
                {
                    if (stage != WindowsStableCustodyStage.AfterTreeCaptured)
                    {
                        return;
                    }
                    replacementAttempted = true;
                    try
                    {
                        TestFiles.Move(markerPath, displacedPath);
                        SetupFixture.Write(markerPath, "replacement");
                        replacementCommitted = true;
                    }
                    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                    {
                    }
                },
                cancellationToken),
            static custody => custody.RevalidateClosedTree());

        ManagedSetupRecoveryFact fact = await probe.ObserveAsync(
            fixture.Root, fixture.StatePath, TestContext.Current.CancellationToken);

        Assert.True(replacementAttempted);
        Assert.True(
            !replacementCommitted || fact.Kind == ManagedSetupRecoveryFactKind.Changed,
            $"A committed replacement returned {fact.Kind}.");
        RestoreDisplacedMarker(markerPath, displacedPath);
        Assert.Equal(before, await fixture.SnapshotAsync());
    }

    /// <summary>Root admission preserves each typed failure and its recovery direction.</summary>
    [Theory]
    [InlineData(ManagedInstallationRootStatus.InvalidDestination, ManagedFirstInstallationMaterializationIssue.InvalidDestination)]
    [InlineData(ManagedInstallationRootStatus.PermissionDenied, ManagedFirstInstallationMaterializationIssue.PermissionDenied)]
    [InlineData(ManagedInstallationRootStatus.Unavailable, ManagedFirstInstallationMaterializationIssue.StateUnavailable)]
    [InlineData(ManagedInstallationRootStatus.Present, ManagedFirstInstallationMaterializationIssue.RecoveryRequired)]
    [InlineData(ManagedInstallationRootStatus.Residue, ManagedFirstInstallationMaterializationIssue.RecoveryRequired)]
    public void MaterializerRetainsRootAdmissionIssue(
        ManagedInstallationRootStatus status, ManagedFirstInstallationMaterializationIssue expected)
    {
        Assert.Equal(expected, FileSystemManagedFirstInstallationRootMaterializer.MapObservedRoot(status));
    }

    /// <summary>State and payload admission failures do not become destination failures or install anything.</summary>
    [Theory]
    [InlineData("state", ManagedFirstInstallationMaterializationIssue.StateUnavailable)]
    [InlineData("opaque", ManagedFirstInstallationMaterializationIssue.SourceChanged)]
    [InlineData("bootstrap-name", ManagedFirstInstallationMaterializationIssue.SourceChanged)]
    public async Task MaterializerRetainsInternalAdmissionIssue(
        string failureKind, ManagedFirstInstallationMaterializationIssue expected)
    {
        SetupFixture.RequireNative();
        using var fixture = new SetupFixture();
        ManagedDistributionPayloadIdentity identity = SetupFixture.PayloadIdentity();
        using IManagedDistributionPayloadCapture payload = failureKind switch
        {
            "state" => new TestPayloadCapture(identity),
            "opaque" => new OpaquePayloadCapture(identity),
            "bootstrap-name" => new TestPayloadCapture(new ManagedDistributionPayloadIdentity(
                SetupFixture.Ceiling, identity.LauncherVersion, identity.SourceCommit,
                identity.LauncherSize, identity.LauncherSha256, identity.DescriptorSize, identity.DescriptorSha256,
                ManagedImmutableBootstrapIdentity.Create(
                    ContractFixture.CreateDescriptor(bootstrapFileName: "Unexpected.Bootstrap.exe"),
                    "Unexpected.Bootstrap.exe", identity.Bootstrap.Length, identity.Bootstrap.Sha256))),
            _ => throw new InvalidOperationException("Undefined admission failure fixture."),
        };
        string statePath = failureKind == "state" ? "relative-state.json" : fixture.StatePath;

        ManagedFirstInstallationMaterializationResult result = await fixture.Materializer().MaterializeAsync(
            fixture.Root, statePath, payload, fixture.Candidate, fixture.Seed, TestContext.Current.CancellationToken);

        Assert.Null(result.Installation);
        Assert.Equal(expected, result.Issue);
        Assert.Equal(0, fixture.Repository.InstallCount);
        Assert.False(Directory.Exists(fixture.Root));
    }

    /// <summary>Residue raced into the held destination is rejected before any source copy or installation.</summary>
    [Theory]
    [InlineData("root")]
    [InlineData("marker")]
    [InlineData("staging")]
    public async Task FinalDestinationAdmissionRejectsRacedResidueBeforeSourceAccess(string residue)
    {
        SetupFixture.RequireNative();
        using var fixture = new SetupFixture();
        var hooks = new ManagedSetupTestHooks
        {
            DestinationCustodyAcquired = (managedRoot, cancellationToken) =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                Assert.Equal(fixture.Root, managedRoot);
                switch (residue)
                {
                    case "root":
                        Directory.CreateDirectory(fixture.Root);
                        break;
                    case "marker":
                        SetupFixture.Write(fixture.MarkerPath, "foreign");
                        break;
                    case "staging":
                        Directory.CreateDirectory(fixture.StagingPath);
                        break;
                    default:
                        throw new InvalidOperationException("Undefined test residue.");
                }
                return ValueTask.CompletedTask;
            },
        };
        using var payload = new TestPayloadCapture(SetupFixture.PayloadIdentity());

        ManagedFirstInstallationMaterializationResult result = await fixture.MaterializeAsync(hooks, payload);

        Assert.Equal(ManagedFirstInstallationMaterializationIssue.RecoveryRequired, result.Issue);
        Assert.Equal(0, payload.CopyCount);
        Assert.Equal(0, fixture.Repository.InstallCount);
    }

    /// <summary>Destination custody blocks renaming the exact parent before source access and permits setup to finish.</summary>
    [Fact]
    public async Task DestinationCustodyBlocksExactParentSwapBeforeSourceAccess()
    {
        SetupFixture.RequireNative();
        using var fixture = new SetupFixture();
        string parent = Path.Combine(fixture.Parent, "install-parent");
        Directory.CreateDirectory(parent);
        string root = Path.Combine(parent, "managed");
        string movedParent = Path.Combine(fixture.Parent, "moved-parent");
        bool swapBlocked = false;
        var hooks = new ManagedSetupTestHooks
        {
            DestinationCustodyAcquired = (_, cancellationToken) =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    Directory.Move(parent, movedParent);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    swapBlocked = true;
                }
                return ValueTask.CompletedTask;
            },
        };
        using var payload = new TestPayloadCapture(SetupFixture.PayloadIdentity());

        ManagedFirstInstallationMaterializationResult result = await fixture.Materializer(hooks).MaterializeAsync(
            root, fixture.StatePath, payload, fixture.Candidate, fixture.Seed, TestContext.Current.CancellationToken);

        Assert.True(swapBlocked);
        Assert.True(result.IsSuccess, result.Issue.ToString());
        using IManagedPromotedFirstInstallation installation = result.Installation!;
        Assert.True(Directory.Exists(root));
        Assert.False(Directory.Exists(movedParent));
    }

    private static void RestoreDisplacedMarker(string markerPath, string displacedPath)
    {
        if (!File.Exists(displacedPath)) return;
        File.Delete(markerPath);
        TestFiles.Move(displacedPath, markerPath);
    }
}
