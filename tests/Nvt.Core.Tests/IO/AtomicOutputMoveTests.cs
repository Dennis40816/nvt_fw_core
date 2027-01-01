// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Files;
using Nvt.Core.IO;
using Nvt.Core.TestSupport;
using TestSymbolicLinks = Nvt.Core.Tests.Files.TestSymbolicLinks;
using Xunit;

namespace Nvt.Core.Tests.IO;

public sealed class AtomicOutputMoveTests : IDisposable
{
    private static readonly byte[] _sourceBytes = [1, 2, 3, 4, 5];
    private static readonly byte[] _priorBytes = [9, 9];
    private readonly TestWorkspace _workspace = TestWorkspace.Create();
    private readonly string _directory;

    public AtomicOutputMoveTests() => _directory = _workspace.RootPath;

    [Fact]
    public async Task WriteAsyncReplacesAnExistingFile()
    {
        var path = Path.Combine(_directory, "doc.json");
        TestFiles.WriteAllBytes(path, _priorBytes);

        await AtomicOutput.WriteAsync(path, (stream, token) => stream.WriteAsync(_sourceBytes, token).AsTask(), TestContext.Current.CancellationToken);

        Assert.Equal(_sourceBytes, await ReadBytesAsync(path));
        Assert.Single(Directory.GetFiles(_directory));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AMovePutsTheContentAtTheTargetAndRemovesTheSource(bool sameVolume)
    {
        var source = Path.Combine(_directory, "draft.json");
        var parent = Path.Combine(_directory, "sub");
        var target = Path.Combine(parent, "project.json");
        TestFiles.WriteAllBytes(source, _sourceBytes);

        await MoveAsync(source, target, sameVolume);

        Assert.Equal(_sourceBytes, await ReadBytesAsync(target));
        Assert.False(File.Exists(source));
        Assert.Single(Directory.GetFiles(parent));
    }

    private static Task MoveAsync(string source, string target, bool sameVolume) =>
        sameVolume
            ? AtomicOutput.MoveAsync(source, target, TestContext.Current.CancellationToken)
            : AtomicOutput.RenameOrCopyAsync(source, target, CrossDeviceRename, TestContext.Current.CancellationToken);

    internal static int CrossDeviceRename(string source, string target)
    {
        Assert.True(File.Exists(source));
        Assert.True(Directory.Exists(Path.GetDirectoryName(target)));
        return 18; // EXDEV
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AMoveReplacesAnExistingTarget(bool sameVolume)
    {
        var source = Path.Combine(_directory, "draft.json");
        var parent = Directory.CreateDirectory(Path.Combine(_directory, "out"));
        var target = Path.Combine(parent.FullName, "project.json");
        TestFiles.WriteAllBytes(source, _sourceBytes);
        TestFiles.WriteAllBytes(target, _priorBytes);

        await MoveAsync(source, target, sameVolume);

        Assert.Equal(_sourceBytes, await ReadBytesAsync(target));
        Assert.False(File.Exists(source));
    }

    [Fact]
    public async Task CrossVolumeFlushFailurePreservesSourceAndExistingTarget()
    {
        var source = Path.Combine(_directory, "draft.bin");
        TestFiles.WriteAllBytes(source, _sourceBytes);

        await AssertFlushFailureAsync(source, CrossDeviceRename);
    }

    [Fact]
    public async Task UnixRenameAcrossMountsUsesTemporaryFileEvenWhenLinkPointsToTargetMount()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "This test needs Unix mounts.");
        const string OtherMount = "/dev/shm";
        Assert.SkipUnless(Directory.Exists(OtherMount) &&
            RegularFileGuard.ReadUnixIdentity(OtherMount)?.Device != RegularFileGuard.ReadUnixIdentity(_directory)?.Device,
            "The test needs a separate shared memory filesystem.");

        var file = Path.Combine(_directory, "draft.bin");
        TestFiles.WriteAllBytes(file, _sourceBytes);
        var link = Path.Combine(OtherMount, $"nvt-{Guid.NewGuid():N}");
        TestSymbolicLinks.CreateFileOrSkip(link, file);
        try
        {
            await AssertFlushFailureAsync(link, renameUnix: null);
            Assert.Equal(file, new FileInfo(link).LinkTarget);
        }
        finally
        {
            File.Delete(link);
        }
    }

    private async Task AssertFlushFailureAsync(string source, Func<string, string, int>? renameUnix)
    {
        var target = Path.Combine(_directory, "published.bin");
        TestFiles.WriteAllBytes(target, _priorBytes);
        var failure = new IOException("Synthetic flush failure.");

        var error = await Assert.ThrowsAsync<IOException>(() => AtomicOutput.RenameOrCopyAsync(
            source, target, renameUnix, TestContext.Current.CancellationToken,
            path => new FlushCallbackFileStream(path, () => throw failure)));

        Assert.Same(failure, error);
        Assert.Equal(_sourceBytes, await ReadBytesAsync(source));
        Assert.Equal(_priorBytes, await ReadBytesAsync(target));
        Assert.Equal(2, Directory.GetFiles(_directory).Length);
    }

    [Theory]
    [InlineData("draft.bin")]
    [InlineData("DRAFT.bin")]
    public async Task CrossDeviceMoveThroughTwoMountsOfOneDirectoryKeepsTheOriginalFile(string targetName)
    {
        var source = Path.Combine(_directory, "draft.bin");
        // Two paths to one directory, without requiring mount or symlink privileges on Windows.
        var target = Path.Combine(_directory, ".", targetName);
        TestFiles.WriteAllBytes(source, _sourceBytes);
        File.SetLastWriteTimeUtc(source, DateTime.UnixEpoch);
        var modified = File.GetLastWriteTimeUtc(source);

        await MoveAsync(source, target, sameVolume: false);

        Assert.Equal(targetName, Path.GetFileName(Assert.Single(Directory.GetFiles(_directory))));
        Assert.Equal(_sourceBytes, await ReadBytesAsync(target));
        Assert.Equal(modified, File.GetLastWriteTimeUtc(target));
    }

    [Fact]
    public async Task CrossDeviceMoveOfSameNameInDifferentDirectoriesCopiesTheFile()
    {
        var source = Path.Combine(_directory, "draft.bin");
        var target = Path.Combine(_directory, "out", "draft.bin");
        TestFiles.WriteAllBytes(source, _sourceBytes);

        await MoveAsync(source, target, sameVolume: false);

        Assert.False(File.Exists(source));
        Assert.Equal(_sourceBytes, await ReadBytesAsync(target));
    }

    [Fact]
    public void UnixCopyPermissionsKeepOnlyTheSourceAccessBits()
    {
        const UnixFileMode PrivateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        const UnixFileMode Executable = PrivateMode | UnixFileMode.UserExecute | UnixFileMode.GroupRead | UnixFileMode.GroupExecute;

        Assert.Equal(PrivateMode, AtomicOutput.CopyPermissions(PrivateMode));
        Assert.Equal(Executable, AtomicOutput.CopyPermissions(Executable | UnixFileMode.SetUser | UnixFileMode.SetGroup));
    }

    [Fact]
    public async Task UnixCrossDeviceMoveKeepsPrivateSourcePermissions()
    {
        if (!OperatingSystem.IsWindows())
        {
            var source = Path.Combine(_directory, "draft.bin");
            var target = Path.Combine(_directory, "out", "published.bin");
            TestFiles.WriteAllBytes(source, _sourceBytes);
            const UnixFileMode PrivateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            File.SetUnixFileMode(source, PrivateMode);

            await AtomicOutput.RenameOrCopyAsync(source, target, CrossDeviceRename, TestContext.Current.CancellationToken);

            Assert.Equal(PrivateMode, File.GetUnixFileMode(target));
            Assert.Equal(_sourceBytes, await ReadBytesAsync(target));
        }
        else
        {
            Assert.Skip("Unix file modes are unavailable on Windows.");
        }
    }

    [Theory]
    [InlineData(13, typeof(UnauthorizedAccessException))] // EACCES
    [InlineData(1, typeof(UnauthorizedAccessException))] // EPERM
    [InlineData(5, typeof(IOException))] // EIO
    public async Task UnixRenameFailureOtherThanCrossDeviceDoesNotCopy(int errno, Type exceptionType)
    {
        var source = Path.Combine(_directory, "draft.bin");
        var target = Path.Combine(_directory, "published.bin");
        TestFiles.WriteAllBytes(source, _sourceBytes);
        TestFiles.WriteAllBytes(target, _priorBytes);

        var error = await Assert.ThrowsAsync(exceptionType, () => AtomicOutput.RenameOrCopyAsync(
            source, target, (_, _) => errno, TestContext.Current.CancellationToken));

        Assert.Equal(errno, Assert.IsType<System.ComponentModel.Win32Exception>(error.InnerException).NativeErrorCode);
        Assert.Equal(_sourceBytes, await ReadBytesAsync(source));
        Assert.Equal(_priorBytes, await ReadBytesAsync(target));
    }

    [Fact]
    public async Task WindowsCrossVolumeMoveOpensSourceBeforeCreatingTargetDirectory()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows enforces file sharing.");
        Assert.SkipWhen(string.Equals(Path.GetPathRoot(_directory), Path.GetPathRoot(AppContext.BaseDirectory),
            StringComparison.OrdinalIgnoreCase), "The test output and temporary directory must be on different drives.");

        var source = Path.Combine(_directory, "draft.bin");
        var parent = Path.Combine(AppContext.BaseDirectory, Guid.NewGuid().ToString("N"));
        var target = Path.Combine(parent, "published.bin");
        TestFiles.WriteAllBytes(source, _sourceBytes);
        using var blocker = File.OpenHandle(source, FileMode.Open, FileAccess.Read, FileShare.None);

        try
        {
            await Assert.ThrowsAsync<IOException>(() =>
                AtomicOutput.MoveAsync(source, target, TestContext.Current.CancellationToken));
            Assert.False(Directory.Exists(parent));
        }
        finally
        {
            if (Directory.Exists(parent)) Directory.Delete(parent);
        }
    }

    [Fact]
    public async Task CrossVolumeMovePreservesSecondWriterContentDuringFlush()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows enforces file sharing.");
        var source = Path.Combine(_directory, "draft.bin");
        var target = Path.Combine(_directory, "out", "published.bin");
        var newer = Path.Combine(_directory, "newer.bin");
        TestFiles.WriteAllBytes(source, _sourceBytes);
        TestFiles.WriteAllBytes(newer, _priorBytes);
        Exception? replacementError = null;

        await AtomicOutput.RenameOrCopyAsync(source, target, CrossDeviceRename, TestContext.Current.CancellationToken,
            path => new FlushCallbackFileStream(path, async () =>
                replacementError = await Record.ExceptionAsync(() =>
                    AtomicOutput.MoveAsync(newer, source, TestContext.Current.CancellationToken))));

        Assert.Equal(_sourceBytes, await ReadBytesAsync(target));
        Assert.True(File.Exists(newer) || File.Exists(source), "The second writer's content was deleted.");
        Assert.True(replacementError is IOException or UnauthorizedAccessException);
        Assert.Equal(_priorBytes, await ReadBytesAsync(newer));
        Assert.False(File.Exists(source));
    }

    [Fact]
    public async Task ThePublicOverloadMovesOnOneVolume()
    {
        var source = Path.Combine(_directory, "draft.json");
        var target = Path.Combine(_directory, "project.json");
        TestFiles.WriteAllBytes(source, _sourceBytes);

        await AtomicOutput.MoveAsync(source, target, TestContext.Current.CancellationToken);

        Assert.Equal(_sourceBytes, await ReadBytesAsync(target));
        Assert.False(File.Exists(source));
    }

    [Fact]
    public async Task AMissingSourceThrowsAndKeepsTheTarget()
    {
        var target = Path.Combine(_directory, "project.json");
        TestFiles.WriteAllBytes(target, _priorBytes);

        await Assert.ThrowsAsync<FileNotFoundException>(() => AtomicOutput.MoveAsync(Path.Combine(_directory, "none.json"), target, TestContext.Current.CancellationToken));

        Assert.Equal(_priorBytes, await ReadBytesAsync(target));
    }

    [Fact]
    public async Task AMoveOntoTheSamePathDoesNothing()
    {
        var path = Path.Combine(_directory, "project.json");
        TestFiles.WriteAllBytes(path, _sourceBytes);

        await AtomicOutput.MoveAsync(path, path, TestContext.Current.CancellationToken);

        Assert.Equal(_sourceBytes, await ReadBytesAsync(path));
    }

    [Fact]
    public async Task ACancelledMoveKeepsTheSourceAndTheTarget()
    {
        var source = Path.Combine(_directory, "draft.json");
        var target = Path.Combine(_directory, "project.json");
        TestFiles.WriteAllBytes(source, _sourceBytes);
        TestFiles.WriteAllBytes(target, _priorBytes);
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => AtomicOutput.MoveAsync(source, target, cancelled.Token));

        Assert.Equal(_sourceBytes, await ReadBytesAsync(source));
        Assert.Equal(_priorBytes, await ReadBytesAsync(target));
        Assert.Equal(2, Directory.GetFiles(_directory).Length);
    }

    [Fact]
    public async Task CrossVolumeMoveCancelledBeforePublishingKeepsTheSourceAndTheTarget()
    {
        var source = Path.Combine(_directory, "draft.bin");
        var target = Path.Combine(_directory, "published.bin");
        TestFiles.WriteAllBytes(source, _sourceBytes);
        TestFiles.WriteAllBytes(target, _priorBytes);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => AtomicOutput.RenameOrCopyAsync(
            source, target, CrossDeviceRename, cancellation.Token,
            path => new FlushCallbackFileStream(path, cancellation.CancelAsync)));

        Assert.Equal(_sourceBytes, await ReadBytesAsync(source));
        Assert.Equal(_priorBytes, await ReadBytesAsync(target));
        Assert.Equal(2, Directory.GetFiles(_directory).Length);
    }

    [Fact]
    public async Task CrossVolumeMoveReportsAFailedSourceDeleteAfterPublishingTheTarget()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows enforces file sharing.");
        var source = Path.Combine(_directory, "draft.bin");
        // Another directory: in the source's own directory the move renames instead of publishing a copy.
        var parent = Directory.CreateDirectory(Path.Combine(_directory, "out")).FullName;
        var target = Path.Combine(parent, "published.bin");
        TestFiles.WriteAllBytes(source, _sourceBytes);
        TestFiles.WriteAllBytes(target, _priorBytes);
        // A reader that does not share delete access, as another application can hold it.
        using var reader = File.OpenHandle(source, FileMode.Open, FileAccess.Read, FileShare.Read);

        await Assert.ThrowsAsync<IOException>(() => AtomicOutput.RenameOrCopyAsync(
            source, target, CrossDeviceRename, TestContext.Current.CancellationToken));

        Assert.Equal(_sourceBytes, await ReadBytesAsync(source));
        Assert.Equal(_sourceBytes, await ReadBytesAsync(target));
        Assert.Single(Directory.GetFiles(_directory));
        Assert.Single(Directory.GetFiles(parent));
    }

    [Fact]
    public async Task ThrowingCancellationCallbackPreservesOutputAndAllowsAnotherWrite()
    {
        var target = Path.Combine(_directory, "stable.bin");
        TestFiles.WriteAllBytes(target, _priorBytes);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var failure = new InvalidOperationException("Synthetic cancellation callback failure.");
        using var registration = cancellation.Token.Register(() => throw failure);

        var error = await Assert.ThrowsAsync<AggregateException>(() => AtomicOutput.WriteAsync(target,
            async (stream, token) =>
            {
                await stream.WriteAsync(_sourceBytes, token);
                await cancellation.CancelAsync();
            }, cancellation.Token));

        Assert.Same(failure, Assert.Single(error.InnerExceptions));
        Assert.Equal(_priorBytes, await ReadBytesAsync(target));
        Assert.Single(Directory.GetFiles(_directory));
        await AtomicOutput.WriteBytesAsync(target, _sourceBytes, TestContext.Current.CancellationToken);
        Assert.Equal(_sourceBytes, await ReadBytesAsync(target));
        Assert.Single(Directory.GetFiles(_directory));
    }

    [Fact]
    public async Task FailedMovePreservesTheSourceAndAllowsRetry()
    {
        var source = Path.Combine(_directory, "draft.bin");
        var target = Path.Combine(_directory, "occupied");
        Directory.CreateDirectory(target);
        var sentinel = Path.Combine(target, "keep.bin");
        TestFiles.WriteAllBytes(source, _sourceBytes);
        TestFiles.WriteAllBytes(sentinel, _priorBytes);

        var error = await Record.ExceptionAsync(() =>
            AtomicOutput.MoveAsync(source, target, TestContext.Current.CancellationToken));

        Assert.True(error is IOException or UnauthorizedAccessException);
        Assert.Equal(_sourceBytes, await ReadBytesAsync(source));
        Assert.Equal(_priorBytes, await ReadBytesAsync(sentinel));
        var retryTarget = Path.Combine(_directory, "published.bin");
        await AtomicOutput.MoveAsync(source, retryTarget, TestContext.Current.CancellationToken);
        Assert.Equal(_sourceBytes, await ReadBytesAsync(retryTarget));
        Assert.False(File.Exists(source));
    }

    [Theory]
    [InlineData(null, "b")]
    [InlineData("a", null)]
    [InlineData("", "b")]
    [InlineData("a", " ")]
    public async Task BlankPathsAreRejected(string? source, string? target)
    {
        await Assert.ThrowsAnyAsync<ArgumentException>(() => AtomicOutput.MoveAsync(source!, target!, TestContext.Current.CancellationToken));
    }

    private sealed class FlushCallbackFileStream(string path, Func<Task> onFlush)
        : FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None,
            64 * 1024, FileOptions.Asynchronous | FileOptions.WriteThrough)
    {
        public override async Task FlushAsync(CancellationToken cancellationToken)
        {
            await onFlush();
            await base.FlushAsync(cancellationToken);
        }
    }

    public void Dispose() => _workspace.Dispose();

    internal static async Task<byte[]> ReadBytesAsync(string path)
    {
        await using var input = File.OpenRead(path);
        using var buffer = new MemoryStream();
        await input.CopyToAsync(buffer, TestContext.Current.CancellationToken);
        return buffer.ToArray();
    }
}
