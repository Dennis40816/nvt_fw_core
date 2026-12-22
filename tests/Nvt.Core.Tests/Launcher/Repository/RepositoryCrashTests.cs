// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.ComponentModel;
using System.Diagnostics;
using System.Reflection;
using System.Text;
using Nvt.Core.Files.Windows;
using Nvt.Core.Launcher.Activation;
using Nvt.Core.Launcher.Repository;
using Nvt.Core.TestSupport;
using Nvt.Core.Tests.Launcher.Contracts;
using Nvt.Core.Tests.Launcher.Verification;
using Xunit;

namespace Nvt.Core.Tests.Launcher.Repository;

/// <summary>Stops a real repository process at deterministic staging and promotion gates.</summary>
public sealed class RepositoryCrashTests
{
    internal const string GatePrefix = "Repository gate: ";

    /// <summary>A hard stop preserves the exact physical prefix without inventing committed admission authority.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task HardStopAfterVerifiedStagingOrPromotionPreservesObservedPrefix(bool afterPromotion)
    {
        RepositoryFixture.RequireWindows();
        var failedSteps = new List<string>();
        using var fixture = new RepositoryFixture(operations: new RepositoryOperations
        {
            InstallFailed = (step, detail) => failedSteps.Add(DescribeFailedStep(step, detail)),
        });
        string marker = fixture.PathFor("installation-gate.txt");
        ChildProcessFixture child;
        try
        {
            child = ChildProcessFixture.Start("pwsh", ProbeArguments(fixture, marker, afterPromotion));
        }
        catch (Win32Exception)
        {
            Assert.Skip("PowerShell 7 is required to load the managed repository crash probe.");
            throw;
        }
        await using ChildProcessFixture process = Assert.IsType<ChildProcessFixture>(child);
        try
        {
            await process.WaitForOutputAsync(GatePrefix, TestContext.Current.CancellationToken);
        }
        catch (Exception ex) when (ex is InvalidOperationException or TimeoutException)
        {
            Assert.Fail($"Repository probe did not reach its physical gate: {ex.Message}\n{process.Output}");
        }
        if (process.HasExited)
        {
            Assert.Fail("Repository probe exited at its physical gate: " + process.Output);
        }
        Assert.True(File.Exists(marker), "Repository probe did not reach its physical gate.");
        string observed = Assert.Single(process.Output.Split('\n'),
            line => line.StartsWith(GatePrefix, StringComparison.Ordinal))[GatePrefix.Length..];
        Assert.Equal(afterPromotion, Directory.Exists(fixture.VersionRoot));
        Assert.True(Directory.Exists(observed));
        Assert.Equal(fixture.Package.Files.Count + 3,
            Directory.EnumerateFiles(observed, "*", SearchOption.AllDirectories).Count());
        process.KillTree();
        _ = await process.WaitForExitAsync(TestContext.Current.CancellationToken);
        await WaitForTreeAsync(fixture, process, Path.Combine(fixture.ManagedRoot, ".staging"), TestContext.Current.CancellationToken);
        if (afterPromotion)
        {
            await WaitForTreeAsync(fixture, process, fixture.VersionRoot, TestContext.Current.CancellationToken);
        }
        await AssertInventoryAfterHardStopAsync(fixture, observed, afterPromotion);
        var restarted = await fixture.InstallAsync();
        Assert.True(restarted.IsSuccess, restarted.IsSuccess ? string.Empty
            : DescribeRestartFailure(fixture, process, restarted.Issue + " at " + string.Join(", ", failedSteps)));
        Assert.Equal(afterPromotion, restarted.WasAlreadyInstalled);
    }

    private static async Task WaitForTreeAsync(RepositoryFixture fixture, ChildProcessFixture probe, string root, CancellationToken cancellationToken)
    {
        long started = TimeProvider.System.GetTimestamp();
        WindowsStableCustodyResult acquired;
        do
        {
            cancellationToken.ThrowIfCancellationRequested();
            acquired = WindowsStablePathCustody.TryAcquireImmutableTree(root,
                fixture.Repository.TreeLimits, cancellationToken);
            if (acquired.IsAcquired)
            {
                acquired.Custody!.Dispose();
                return;
            }
            if (acquired.Issue != WindowsStableCustodyIssue.Contended)
            {
                Assert.Fail(DescribeRestartFailure(fixture, probe, "Tree acquisition failed: " + acquired.Issue));
            }
            await Task.Yield();
        }
        while (TimeProvider.System.GetElapsedTime(started) < SignalWait.DefaultWatchdog);
        Assert.Fail(DescribeRestartFailure(fixture, probe, "Tree acquisition timed out: " + acquired.Issue));
    }

    // An exception is reduced to its HResult and its source file names and lines. Its message can hold a machine path.
    internal static string DescribeFailedStep(string step, object detail) => detail is Exception exception
        ? $"{step}: 0x{exception.HResult:X8} at " + string.Join(" < ", new StackTrace(exception, fNeedFileInfo: true)
            .GetFrames().Where(frame => frame.GetFileName() is not null)
            .Select(frame => $"{Path.GetFileName(frame.GetFileName())}:{frame.GetFileLineNumber()}"))
        : $"{step}: {detail}";

    /// <summary>
    /// Names the evidence that a failed restart needs: the issue, the failing step, whether the probe root has exited, and the names and
    /// sizes of everything under the fixture root. Paths are relative, so the message holds no machine path.
    /// </summary>
    private static string DescribeRestartFailure(RepositoryFixture fixture, ChildProcessFixture probe, string issue)
    {
        var text = new StringBuilder("Restart issue ").Append(issue)
            .Append(". Probe root exited: ").Append(probe.HasExited).Append('.');
        string root = Path.GetDirectoryName(fixture.ManagedRoot)!;
        try
        {
            text.Append(" Entries under the fixture root (relative path, bytes):");
            foreach (string path in Directory.EnumerateFileSystemEntries(root, "*", SearchOption.AllDirectories)
                .Select(entry => Path.GetRelativePath(root, entry)).Order(StringComparer.Ordinal).Take(80))
            {
                string full = Path.Combine(root, path);
                text.Append("\n  ").Append(path).Append(Directory.Exists(full) ? "/" : " " + new FileInfo(full).Length);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            text.Append(" The listing failed with ").Append(exception.GetType().Name).Append('.');
        }
        return text.ToString();
    }

    private static string[] ProbeArguments(RepositoryFixture fixture, string marker, bool afterPromotion)
    {
        var inputs = new Dictionary<string, string>
        {
            ["CORE"] = typeof(FileSystemManagedVersionRepository).Assembly.Location,
            ["TESTS"] = Assembly.GetExecutingAssembly().Location,
            ["ROOT"] = Path.GetDirectoryName(fixture.ManagedRoot)!,
            ["MARKER"] = marker,
            ["STAGE"] = afterPromotion ? "1" : "0",
        };
        string script = string.Join('\n', inputs.Select(input =>
            $"$env:NVT_REPOSITORY_PROBE_{input.Key} = '{input.Value.Replace("'", "''", StringComparison.Ordinal)}'"))
            // The fixture decodes output as UTF-8; a redirected console would otherwise use the OEM code page.
            + "\n[Console]::OutputEncoding = [Text.Encoding]::UTF8\n" + ChildScript;
        return ["-NoProfile", "-NonInteractive", "-EncodedCommand", Convert.ToBase64String(Encoding.Unicode.GetBytes(script))];
    }

    private static async Task AssertInventoryAfterHardStopAsync(RepositoryFixture fixture, string observed, bool afterPromotion)
    {
        var inventory = await fixture.Repository.InventoryAsync(fixture.ManagedRoot, [], null, null, null,
            TestContext.Current.CancellationToken);
        Assert.True(inventory.IsSuccess);
        if (afterPromotion)
        {
            var row = Assert.Single(inventory.Inventory!.Versions);
            Assert.Equal(ManagedVersionAdmissionState.Unadmitted, row.AdmissionState);
            Assert.Equal(ManagedVersionIntegrity.Healthy, row.Integrity);
        }
        else
        {
            Assert.Empty(inventory.Inventory!.Versions);
            Assert.True(Directory.Exists(observed));
        }
    }

    private const string ChildScript = """
        $ErrorActionPreference = 'Stop'
        [void][System.Reflection.Assembly]::LoadFrom($env:NVT_REPOSITORY_PROBE_CORE)
        $assembly = [System.Reflection.Assembly]::LoadFrom($env:NVT_REPOSITORY_PROBE_TESTS)
        $probe = $assembly.GetType('Nvt.Core.Tests.Launcher.Repository.InstallationCrashProbe', $true)
        $method = $probe.GetMethod('Run', [System.Reflection.BindingFlags]'Static, NonPublic')
        [void]$method.Invoke($null, [object[]]@($env:NVT_REPOSITORY_PROBE_ROOT, $env:NVT_REPOSITORY_PROBE_MARKER, ($env:NVT_REPOSITORY_PROBE_STAGE -eq '1')))
        """;
}

internal static class InstallationCrashProbe
{
    internal static void Run(string fixtureRoot, string marker, bool afterPromotion)
    {
        var package = PackageFixture.Create(new Dictionary<string, byte[]>(StringComparer.Ordinal)
        {
            [ContractFixture.ApplicationPath] = RepositoryFixture.PortableExecutable(),
            ["reference/nested/data.bin"] = [1, 2, 3, 4],
            ["README.txt"] = "readme"u8.ToArray(),
        });
        // The parent wrote the source package; ZIP entry times differ between runs, so hash the parent's bytes.
        string sourcePackage = Path.Combine(fixtureRoot, "source", Assert.IsType<string>(package.Candidate.PackagePath.Value));
        var candidate = package.CandidateFor(TestFiles.ReadAllBytes(sourcePackage));
        void Hold(string path)
        {
            // Publish the complete marker atomically so the parent never reads a partial file.
            string pending = marker + ".pending";
            TestFiles.WriteAllText(pending, path);
            TestFiles.Move(pending, marker);
            Console.WriteLine(RepositoryCrashTests.GatePrefix + path);
            using var gate = new ManualResetEvent(false);
            gate.WaitOne();
        }
        var operations = new RepositoryOperations
        {
            BeforePackagePromotion = afterPromotion ? null : Hold,
            AfterPromotion = afterPromotion ? Hold : null,
        };
        var repository = new FileSystemManagedVersionRepository(ContractFixture.Descriptor, package.Policy,
            PackageFixture.FrozenLimits, new AdmissionCodec(), operations);
        var result = TaskBlock.UntilComplete(repository.InstallAsync(
            Path.Combine(fixtureRoot, "managed"), Path.Combine(fixtureRoot, "source"),
            candidate, CancellationToken.None).AsTask());
        throw new InvalidOperationException("Repository probe completed before its gate: " + result.Issue);
    }
}
