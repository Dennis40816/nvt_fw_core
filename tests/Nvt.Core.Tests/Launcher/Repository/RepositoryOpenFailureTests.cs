// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Files.Windows;
using Nvt.Core.Launcher.Contracts;
using Nvt.Core.Launcher.Repository;
using Nvt.Core.TestSupport;
using Nvt.Core.Tests.Files.Windows;
using Xunit;

namespace Nvt.Core.Tests.Launcher.Repository;

/// <summary>Checks that the failing-step hook names the failed open: its step, its relative name and its native status.</summary>
public sealed class RepositoryOpenFailureTests
{
    /// <summary>
    /// An open handle that does not share reads blocks the installed-tree capture. The hook names the held parent (".."),
    /// root (".") or payload file, and STATUS_SHARING_VIOLATION. The public result keeps its stable detail.
    /// </summary>
    [Theory]
    [InlineData("..", true)]
    [InlineData(".", true)]
    [InlineData("reference/nested/data.bin", false)]
    public async Task HeldInstalledEntryNamesItsSharingViolationAsync(string relativePath, bool directory)
    {
        RepositoryFixture.RequireWindows();
        var steps = new List<string>();
        using RepositoryFixture fixture = RecordingFailedSteps(steps);
        Assert.True((await fixture.InstallAsync()).IsSuccess);
        string held = Path.GetFullPath(fixture.InstalledPath(relativePath));
        ManagedVersionInstallResult result;
        using (WindowsStablePathCustodyAcquisitionContractTests.OpenProbe(held, directory))
        {
            result = await fixture.InstallAsync();
        }

        Assert.Equal(ManagedVersionInstallIssue.IdentityConflict, result.Issue);
        Assert.Equal("existing-capture:Contended", result.FailureDetail);
        string failed = Assert.Single(steps);
        Assert.Equal($"AcquireInstalledTree: Open {relativePath}: 0xC0000043", failed);
        Assert.DoesNotContain(fixture.ManagedRoot, failed, StringComparison.OrdinalIgnoreCase);
        Assert.True((await fixture.InstallAsync()).IsSuccess);
    }

    /// <summary>
    /// A held staging or versions directory makes the version-tree creation name that open and the sharing violation.
    /// </summary>
    [Theory]
    [InlineData(".staging")]
    [InlineData("versions")]
    public async Task HeldVersionParentNamesItsSharingViolationAsync(string parentName)
    {
        RepositoryFixture.RequireWindows();
        var steps = new List<string>();
        using RepositoryFixture fixture = RecordingFailedSteps(steps);
        string parent = Directory.CreateDirectory(Path.Combine(fixture.ManagedRoot, parentName)).FullName;
        ManagedVersionInstallResult result;
        using (WindowsStablePathCustodyAcquisitionContractTests.OpenProbe(parent, directory: true))
        {
            result = await fixture.InstallAsync();
        }

        Assert.Equal(ManagedVersionInstallIssue.PromotionFailed, result.Issue);
        Assert.Equal("version-tree-creation:Contended", result.FailureDetail);
        Assert.Equal($"CreateVersionTree: OpenOrCreate {parentName}: 0xC0000043", Assert.Single(steps));
    }

    /// <summary>The hook text pads a small Win32 error or a 0 status to eight hex digits, like an NTSTATUS.</summary>
    [Theory]
    [InlineData(0, "CheckType .staging: 0x00000000")]
    [InlineData(32, "CheckType .staging: 0x00000020")]
    public void OpenFailureTextPadsTheStatusToEightHexDigits(int status, string expected) =>
        Assert.Equal(expected, new WindowsStableOpenFailure("CheckType", ".staging", status).ToString());

    /// <summary>A file where the staging directory belongs names the status behind the ReparsePoint issue.</summary>
    [Fact]
    public async Task StagingFileNamesTheStatusBehindReparsePointAsync()
    {
        RepositoryFixture.RequireWindows();
        var steps = new List<string>();
        using RepositoryFixture fixture = RecordingFailedSteps(steps);
        await TestFiles.WriteAllTextAsync(Path.Combine(fixture.ManagedRoot, ".staging"), "file",
            TestContext.Current.CancellationToken);

        ManagedVersionInstallResult result = await fixture.InstallAsync();

        Assert.Equal(ManagedVersionInstallIssue.PromotionFailed, result.Issue);
        Assert.Equal("version-tree-creation:ReparsePoint", result.FailureDetail);
        Assert.Equal("CreateVersionTree: OpenOrCreate .staging: 0xC0000103", Assert.Single(steps));
    }

    private static RepositoryFixture RecordingFailedSteps(List<string> steps) => new(operations: new RepositoryOperations
    {
        InstallFailed = (step, detail) => steps.Add(RepositoryCrashTests.DescribeFailedStep(step, detail)),
    });
}
