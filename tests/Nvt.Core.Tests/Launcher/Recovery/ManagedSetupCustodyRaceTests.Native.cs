// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Microsoft.Win32.SafeHandles;
using Nvt.Core.Files.Windows;
using Nvt.Core.Launcher.Recovery;
using Nvt.Core.Launcher.Setup;
using Xunit;

namespace Nvt.Core.Tests.Launcher.Recovery;

public sealed partial class ManagedSetupCustodyRaceTests
{
    /// <summary>Handle-bound marker and staging creation retain existing entries as recovery evidence.</summary>
    [Fact]
    public void HandleBoundCreateCollisionsReturnRecoveryRequired()
    {
        SetupFixture.RequireNative();
        using var fixture = new SetupFixture();
        Assert.Equal(ManagedFirstInstallationMaterializationIssue.None,
            ManagedSetupDestinationCustody.TryAcquire(fixture.Root, out var custody));
        using (custody)
        {
            Assert.Equal(ManagedFirstInstallationMaterializationIssue.None,
                custody!.AdmitFreshDestination(SetupFixture.Layout.WriteProbePrefix));
            SetupFixture.Write(fixture.MarkerPath, "foreign");
            ManagedFirstInstallationMaterializationIssue markerIssue = custody.CreateMarker(
                Path.GetFileName(fixture.MarkerPath), out SafeFileHandle markerHandle);
            markerHandle.Dispose();
            File.Delete(fixture.MarkerPath);
            Directory.CreateDirectory(fixture.StagingPath);
            ManagedFirstInstallationMaterializationIssue stagingIssue = custody.CreateStaging(
                fixture.StagingPath, Path.Combine(fixture.StagingPath, Guid.NewGuid().ToString("N")));

            Assert.Equal(ManagedFirstInstallationMaterializationIssue.RecoveryRequired, markerIssue);
            Assert.Equal(ManagedFirstInstallationMaterializationIssue.RecoveryRequired, stagingIssue);
        }
    }

    /// <summary>A reserved marker held exclusively or pending deletion blocks fresh destination admission.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReservedMarkerHandleRaceReturnsRecoveryRequired(bool deletePending)
    {
        SetupFixture.RequireNative();
        using var fixture = new SetupFixture();
        Assert.Equal(ManagedFirstInstallationMaterializationIssue.None,
            ManagedSetupDestinationCustody.TryAcquire(fixture.Root, out var custody));
        using (custody)
        {
            using SafeFileHandle held = File.OpenHandle(
                fixture.MarkerPath, FileMode.CreateNew, FileAccess.ReadWrite,
                deletePending ? FileShare.ReadWrite | FileShare.Delete : FileShare.None,
                deletePending ? FileOptions.DeleteOnClose : FileOptions.None);

            Assert.Equal(ManagedFirstInstallationMaterializationIssue.RecoveryRequired,
                custody!.AdmitFreshDestination(SetupFixture.Layout.WriteProbePrefix));
        }
    }

    /// <summary>A marker directory or staging file raced into a reserved name remains recovery evidence.</summary>
    [Fact]
    public void ReservedEntryTypeRaceReturnsRecoveryRequired()
    {
        SetupFixture.RequireNative();
        using var fixture = new SetupFixture();
        Assert.Equal(ManagedFirstInstallationMaterializationIssue.None,
            ManagedSetupDestinationCustody.TryAcquire(fixture.Root, out var custody));
        using (custody)
        {
            Directory.CreateDirectory(fixture.MarkerPath);
            ManagedFirstInstallationMaterializationIssue markerIssue = custody!.CreateMarker(
                Path.GetFileName(fixture.MarkerPath), out SafeFileHandle markerHandle);
            markerHandle.Dispose();
            Directory.Delete(fixture.MarkerPath);
            SetupFixture.Write(fixture.StagingPath, "foreign");
            ManagedFirstInstallationMaterializationIssue stagingIssue = custody.CreateStaging(
                fixture.StagingPath, Path.Combine(fixture.StagingPath, Guid.NewGuid().ToString("N")));

            Assert.Equal(ManagedFirstInstallationMaterializationIssue.RecoveryRequired, markerIssue);
            Assert.Equal(ManagedFirstInstallationMaterializationIssue.RecoveryRequired, stagingIssue);
        }
    }

    /// <summary>The rename buffer uses the documented filename offsets for both supported pointer widths.</summary>
    [Theory]
    [InlineData(4, 12)]
    [InlineData(8, 20)]
    public void RenameBufferUsesDocumentedFileNameOffset(int pointerSize, int expectedOffset)
    {
        Assert.Equal(expectedOffset, WindowsStablePathCustody.GetRenameFileNameOffset(pointerSize));
    }
}
