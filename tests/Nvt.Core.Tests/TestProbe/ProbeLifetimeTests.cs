// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Diagnostics;
using System.Globalization;
using Xunit;
using TestFiles = Nvt.Core.TestSupport.TestFiles;

namespace Nvt.Core.Tests.TestProbe;

[Collection(nameof(ProbeEnvironmentGroup))]
public sealed class ProbeLifetimeTests
{
    private static readonly string[] _portableWaitingModes = ["silent-wait", "tree-grandchild", "hold-lock"];
    private static readonly string[] _windowsWaitingModes = ["tree-root-wait", "orphan-chain-root"];

    // A waiting mode stays alive until the test creates its release file, so these tests do not depend on a clock.
    // One test runs its modes at the same time.
    [Fact]
    public Task PortableWaitingModesWriteTheirMarkersAndExitZeroWhenReleased() =>
        Task.WhenAll(_portableWaitingModes.Select(WaitingModeAsync));

    [Fact]
    public Task WindowsWaitingModesWriteTheirMarkersAndExitZeroWhenReleased()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Descendant handle inheritance requires Windows.");
        return Task.WhenAll(_windowsWaitingModes.Select(WaitingModeAsync));
    }

    private static async Task WaitingModeAsync(string mode)
    {
        await using var workspace = new ProbeWorkspace();
        string marker = workspace.PathFor("leaf.pid");
        string lockPath = workspace.PathFor("lock.dat");
        string lockReady = workspace.PathFor("lock.ready");
        string release = workspace.PathFor("release.flag");
        workspace.WatchTree(marker);
        string[] arguments = mode == "hold-lock"
            ? ["--mode", mode, "--lock-path", lockPath, "--lock-ready", lockReady]
            : mode == "silent-wait" ? ["--mode", mode] : ["--mode", mode, "--tree-marker", marker];
        var process = workspace.Start(arguments, info =>
        {
            info.Environment["CORE_TEST_PROBE_RELEASE_PATH"] = release;
            if (mode == "tree-grandchild")
            {
                info.Environment["CORE_TEST_LIFETIME_JOB"] = "missing-job";
            }
        });
        if (mode == "hold-lock")
        {
            Assert.Equal("STARTED", await process.StandardOutput.ReadLineAsync(TestContext.Current.CancellationToken)
                .AsTask().WaitAsync(ProbeWorkspace.Bound, TestContext.Current.CancellationToken));
            await ProbeWorkspace.MarkerAsync(lockReady);
            Assert.Equal("LOCK_HELD", await process.StandardOutput.ReadLineAsync(TestContext.Current.CancellationToken)
                .AsTask().WaitAsync(ProbeWorkspace.Bound, TestContext.Current.CancellationToken));
            await ProbeWorkspace.FileAsync(lockReady, "ready");
            Assert.Throws<IOException>(() => { using var contender = File.Open(lockPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None); });
        }
        else if (mode != "silent-wait")
        {
            await ProbeWorkspace.MarkerAsync(marker);
            string pid = await TestFiles.ReadAllTextAsync(marker, TestContext.Current.CancellationToken);
            Assert.True(int.TryParse(pid, NumberStyles.None, CultureInfo.InvariantCulture, out int id));
            Assert.Equal(id.ToString(CultureInfo.InvariantCulture), pid);
            if (mode == "tree-grandchild")
            {
                Assert.Equal(process.Id, id);
            }
            else
            {
                var child = await workspace.ChildAsync(marker);
                Assert.False(child.HasExited);
                Assert.NotEqual(process.Id, child.Id);
            }
            if (mode == "orphan-chain-root")
            {
                await ProbeWorkspace.MarkerAsync(marker + ".ready");
                await ProbeWorkspace.FileAsync(marker + ".ready", "ready");
                int middleId = int.Parse(await TestFiles.ReadAllTextAsync(marker + ".middle", TestContext.Current.CancellationToken), CultureInfo.InvariantCulture);
                try
                {
                    using var middle = Process.GetProcessById(middleId);
                    Assert.True(middle.HasExited);
                }
                catch (ArgumentException)
                {
                    // The process table no longer contains the exited middle process.
                }
            }
        }
        Assert.False(process.HasExited, "The probe left its waiting mode before the release file existed.");
        using (File.Create(release))
        {
        }
        await ProbeWorkspace.ExitAsync(process, 0, 20);
        Assert.Empty(await ProbeWorkspace.ReadAsync(process.StandardOutput));
        Assert.Empty(await ProbeWorkspace.ReadAsync(process.StandardError));
        if (mode == "hold-lock")
        {
            using var released = File.Open(lockPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            Assert.Equal(0, released.Length);
        }
        if (mode == "silent-wait")
        {
            Assert.Equal([release], Directory.GetFiles(workspace.Root));
        }
    }

    [Fact]
    public async Task ContendedLockReturnsOneAndWritesOnlyStarted()
    {
        await using var workspace = new ProbeWorkspace();
        string path = workspace.PathFor("lock.dat");
        string ready = workspace.PathFor("lock.ready");
        using var held = File.Open(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        var process = workspace.Start(["--mode", "hold-lock", "--lock-path", path, "--lock-ready", ready]);
        await ProbeWorkspace.ExitAsync(process, 1);
        Assert.Equal("STARTED" + Environment.NewLine, await ProbeWorkspace.ReadAsync(process.StandardOutput));
        Assert.NotEmpty(await ProbeWorkspace.ReadAsync(process.StandardError));
        Assert.False(File.Exists(ready));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FailedJobJoinReturnsTwentyFourAndOneErrorLine(bool invalidHandle)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Named Jobs require Windows.");
        await using var workspace = new ProbeWorkspace();
        using var job = new ProbeJob();
        var process = workspace.Start(["--mode", "exit"], info =>
        {
            info.Environment["CORE_TEST_LIFETIME_JOB"] = invalidHandle ? job.Name : "missing-" + Guid.NewGuid().ToString("N");
            if (invalidHandle)
            {
                info.Environment["CORE_TEST_LIFETIME_HANDLE"] = "123456789";
            }
        });
        await ProbeWorkspace.ExitAsync(process, 24);
        string error = await ProbeWorkspace.ReadAsync(process.StandardError);
        Assert.Contains("Job join", error, StringComparison.Ordinal);
        Assert.Single(error.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries));
        Assert.Empty(await ProbeWorkspace.ReadAsync(process.StandardOutput));
        Assert.Empty(Directory.GetFiles(workspace.Root));
    }

    [Fact]
    public async Task TerminatingJobEndsRootAndInheritedDescendant()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Named Jobs require Windows.");
        await using var workspace = new ProbeWorkspace();
        using var job = new ProbeJob();
        string marker = workspace.PathFor("leaf.pid");
        workspace.WatchTree(marker);
        var root = workspace.Start(["--mode", "tree-root-wait", "--tree-marker", marker], info =>
        {
            info.Environment["CORE_TEST_LIFETIME_JOB"] = job.Name;
            info.Environment["CORE_TEST_LIFETIME_CONTEXT"] = "synthetic";
            info.Environment["CORE_TEST_LIFETIME_STATE_PATH"] = "synthetic";
            info.Environment["CORE_TEST_LIFETIME_KIND"] = "synthetic";
        });
        var child = await workspace.ChildAsync(marker);
        Assert.True(job.Contains(root));
        Assert.True(job.Contains(child));
        job.Terminate(42);
        await ProbeWorkspace.ExitAsync(root, 42);
        await ProbeWorkspace.ExitAsync(child, 42);
        Assert.Empty(await ProbeWorkspace.ReadAsync(root.StandardOutput));
        Assert.Empty(await ProbeWorkspace.ReadAsync(root.StandardError));
    }

    [Fact]
    public void DisposedJobAllowsAnotherDisposeButRefusesTerminate()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Named Jobs require Windows.");
        using var job = new ProbeJob();
        job.Dispose();
        job.Dispose();
        Assert.Throws<ObjectDisposedException>(() => job.Terminate(42));
    }
}
