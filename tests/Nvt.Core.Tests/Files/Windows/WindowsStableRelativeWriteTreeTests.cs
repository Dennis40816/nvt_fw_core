// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Files.Windows;
using Nvt.Core.TestSupport;
using Xunit;
using Nvt.Core.Launcher.Contracts;

namespace Nvt.Core.Tests.Files.Windows;

/// <summary>Exercises relative writes, held promotion and exact cleanup ownership.</summary>
public sealed class WindowsStableRelativeWriteTreeTests
{
    /// <summary>The held staging parent permits rename and exact final-tree rollback.</summary>
    [Fact]
    public void PreparedTreePromotesWithHeldParentAndDeletesExactFinalTree()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows native custody is required.");
        using var workspace = new TestWorkspace();
        string managedRoot = Directory.CreateDirectory(workspace.PathFor("managed")).FullName;
        Assert.Equal(
            WindowsStableCustodyIssue.None,
            WindowsStableRelativeWriteRoot.TryAcquire(
                managedRoot,
                out WindowsStableRelativeWriteRoot? acquiredRoot));
        using WindowsStableRelativeWriteRoot writeRoot = acquiredRoot!;
        Assert.Equal(
            WindowsStableCustodyIssue.None,
            writeRoot.TryCreateVersionTree(
                "0.10.6",
                ".staging",
                "versions",
                new WindowsStableTreeReservation(
                    Files: 1,
                    Directories: 1,
                    Bytes: 4,
                    new WindowsStableTreeLimits(1, 1, 4)),
                maximumRelativePathCharacters: 512,
                isSafeRelativePayloadPath: ContractValidation.IsSafeRelativePath,
                afterDirectoryCreated: null,
                out WindowsStableRelativeWriteTree? createdTree));
        using WindowsStableRelativeWriteTree tree = createdTree!;
        using (FileStream payload = tree.CreateFile("nested/payload.bin"))
        {
            payload.Write([1, 2, 3, 4]);
        }

        Assert.Equal(WindowsStableCustodyIssue.None, tree.PrepareForPromotion());
        Assert.Equal(WindowsStableCustodyIssue.None, tree.Promote());
        string finalPath = Path.Combine(managedRoot, "versions", "0.10.6");
        WindowsStableCustodyResult captured = tree.CapturePromotedImmutableTree(
            finalPath,
            TestContext.Current.CancellationToken);
        Assert.True(captured.IsAcquired);
        captured.Custody!.Dispose();

        Assert.Equal(WindowsStableCustodyIssue.None, tree.RollbackPromotionAndCleanup());
        Assert.False(Directory.Exists(finalPath));
        Assert.False(Directory.Exists(tree.StagingPath));
    }

    /// <summary>Cancellation cannot prevent rollback, and repeating cleanup preserves a later staging replacement.</summary>
    [Fact]
    public void PromotedTreeCancellationCleansHeldRootAndPreservesForeignStagingReplacement()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows native custody is required.");
        using var workspace = new TestWorkspace();
        string managedRoot = Directory.CreateDirectory(workspace.PathFor("managed")).FullName;
        Assert.Equal(
            WindowsStableCustodyIssue.None,
            WindowsStableRelativeWriteRoot.TryAcquire(
                managedRoot,
                out WindowsStableRelativeWriteRoot? acquiredRoot));
        using WindowsStableRelativeWriteRoot writeRoot = acquiredRoot!;
        Assert.Equal(
            WindowsStableCustodyIssue.None,
            writeRoot.TryCreateVersionTree(
                "0.10.6",
                ".staging",
                "versions",
                new WindowsStableTreeReservation(
                    Files: 1,
                    Directories: 1,
                    Bytes: 4,
                    new WindowsStableTreeLimits(1, 1, 4)),
                maximumRelativePathCharacters: 512,
                isSafeRelativePayloadPath: ContractValidation.IsSafeRelativePath,
                afterDirectoryCreated: null,
                out WindowsStableRelativeWriteTree? createdTree));
        using WindowsStableRelativeWriteTree tree = createdTree!;
        using (FileStream payload = tree.CreateFile("nested/payload.bin"))
        {
            payload.Write([1, 2, 3, 4]);
        }

        Assert.Equal(WindowsStableCustodyIssue.None, tree.PrepareForPromotion());
        Assert.Equal(WindowsStableCustodyIssue.None, tree.Promote());
        string finalPath = Path.Combine(managedRoot, "versions", "0.10.6");
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.Cancel();

        _ = Assert.ThrowsAny<OperationCanceledException>(() =>
            tree.CapturePromotedImmutableTree(finalPath, cancellation.Token));

        Assert.Equal(WindowsStableCustodyIssue.None, tree.RollbackPromotionAndCleanup());
        Assert.False(Directory.Exists(finalPath));
        Assert.False(Directory.Exists(tree.StagingPath));

        _ = Directory.CreateDirectory(tree.StagingPath);
        string foreign = Path.Combine(tree.StagingPath, "foreign.txt");
        TestFiles.WriteAllText(foreign, "foreign");
        Assert.Equal(WindowsStableCustodyIssue.None, tree.Cleanup());
        Assert.Equal("foreign", TestFiles.ReadAllText(foreign));
    }

    /// <summary>A released descendant replacement is never mistaken for an owned file.</summary>
    [Fact]
    public void PreparedTreeRejectsAndPreservesSubstitutedDescendant()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows native custody is required.");
        using var workspace = new TestWorkspace();
        string managedRoot = Directory.CreateDirectory(workspace.PathFor("managed")).FullName;
        Assert.Equal(
            WindowsStableCustodyIssue.None,
            WindowsStableRelativeWriteRoot.TryAcquire(
                managedRoot,
                out WindowsStableRelativeWriteRoot? acquiredRoot));
        using WindowsStableRelativeWriteRoot writeRoot = acquiredRoot!;
        Assert.Equal(
            WindowsStableCustodyIssue.None,
            writeRoot.TryCreateVersionTree(
                "0.10.6",
                ".staging",
                "versions",
                new WindowsStableTreeReservation(
                    Files: 1,
                    Directories: 1,
                    Bytes: 4,
                    new WindowsStableTreeLimits(1, 1, 16)),
                maximumRelativePathCharacters: 512,
                isSafeRelativePayloadPath: ContractValidation.IsSafeRelativePath,
                afterDirectoryCreated: null,
                out WindowsStableRelativeWriteTree? createdTree));
        using WindowsStableRelativeWriteTree tree = createdTree!;
        using (FileStream payload = tree.CreateFile("nested/payload.bin"))
        {
            payload.Write([1, 2, 3, 4]);
        }
        Assert.Equal(WindowsStableCustodyIssue.None, tree.PrepareForPromotion());
        string stagedPayload = Path.Combine(tree.StagingPath, "nested", "payload.bin");
        string releasedOriginal = workspace.PathFor("released-original.bin");
        TestFiles.Move(stagedPayload, releasedOriginal);
        TestFiles.WriteAllText(stagedPayload, "foreign");

        Assert.Equal(WindowsStableCustodyIssue.None, tree.Promote());
        string finalPath = Path.Combine(managedRoot, "versions", "0.10.6");
        WindowsStableCustodyResult captured = tree.CapturePromotedImmutableTree(
            finalPath,
            TestContext.Current.CancellationToken);
        Assert.False(captured.IsAcquired);
        Assert.Equal(WindowsStableCustodyIssue.Changed, captured.Issue);
        Assert.Equal("foreign", TestFiles.ReadAllText(Path.Combine(finalPath, "nested", "payload.bin")));

        Assert.Equal(WindowsStableCustodyIssue.Changed, tree.RollbackPromotionAndCleanup());
        Assert.False(Directory.Exists(finalPath));
        Assert.Equal("foreign"u8.ToArray(), TestFiles.ReadAllBytes(stagedPayload));
        Assert.Equal([1, 2, 3, 4], TestFiles.ReadAllBytes(releasedOriginal));
    }


}
