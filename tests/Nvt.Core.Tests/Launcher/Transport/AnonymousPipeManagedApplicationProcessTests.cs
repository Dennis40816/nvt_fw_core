// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using Nvt.Core.Launcher.Coordination;
using Nvt.Core.Launcher.Transport;
using Nvt.Core.TestSupport;
using Nvt.Core.Tests.Processes;
using Xunit;

namespace Nvt.Core.Tests.Launcher.Transport;

/// <summary>Exercises parent-side READY, physical deadlines, final custody, and Job cleanup with the shared BCL probe.</summary>
[Collection(ProcessSerialCollection.Name)]
public sealed class AnonymousPipeManagedApplicationProcessTests
{
    /// <summary>A busy application lease stays unconfirmed when the deadline fires during acquisition.</summary>
    [Fact]
    public async Task BusyApplicationLeaseAtDeadlineIsTerminationUnconfirmedAsync()
    {
        LinkedLauncherProbe.RequireWindows();
        using var workspace = TestWorkspace.Create();
        string statePath = workspace.GetPath("state/version-manager.v1.json");
        ManagedLifetimeProtocol protocol = LinkedLauncherProbe.Protocol;
        using ManagedProcessLifetimeLease? held = ManagedProcessLifetimeLease.TryAcquire(
            protocol, statePath, ManagedProcessLifetimeKind.Application);
        Assert.NotNull(held);
        using var expiry = new CancellationTokenSource();
        using var executableLease = new TransportFixture.ExecutableLease(workspace.GetPath("must-not-start.exe"), workspace.RootPath);
        bool validationReached = false;
        var hooks = new ManagedProcessStartHooks(
            BeforeStartValidation: _ => validationReached = true,
            DeadlineSignal: expiry.Token,
            AfterLifetimeAcquisition: expiry.Cancel);
        var adapter = new AnonymousPipeManagedApplicationProcess(
            TransportFixture.Descriptor, TransportFixture.ApplicationReadyCharacters, statePath,
            LinkedLauncherProbe.Protocol.JobNamePrefix, ManagedProcessTermination.Instance, hooks);

        ManagedProcessStartResult result = await adapter.StartUntilReadyAsync(
            workspace.RootPath, TransportFixture.Version, executableLease, TimeSpan.FromDays(1),
            TestContext.Current.CancellationToken);

        Assert.Equal(new ManagedProcessStartResult(ManagedProcessStartOutcome.TerminationUnconfirmed, null), result);
        Assert.True(expiry.IsCancellationRequested);
        Assert.False(validationReached);
    }

    /// <summary>The exact signal succeeds and the original lifetime observation completes within ten seconds.</summary>
    [Fact]
    public async Task ExactReadySignalSucceeds()
    {
        LinkedLauncherProbe.RequireWindows();
        using var fixture = ApplicationProbe.Create();
        fixture.RequireLifetimeCustodyCapability();
        ManagedProcessStartResult result = await fixture.RunAsync("ready", cancellationToken: TestContext.Current.CancellationToken);
        await WaitForApplicationLifetimeExitAsync(fixture.StatePath);
        Assert.Equal(ManagedProcessStartOutcome.Ready, result.Outcome);
    }

    /// <summary>Malformed UTF-8 is mapped to the frozen invalid-signal outcome.</summary>
    [Fact]
    public async Task InvalidUtf8ReadySignalIsRejected()
    {
        LinkedLauncherProbe.RequireWindows();
        using var fixture = ApplicationProbe.Create();
        ManagedProcessStartResult result = await fixture.RunAsync("invalid-utf8", cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(ManagedProcessStartOutcome.InvalidReadySignal, result.Outcome);
    }

    /// <summary>Oversized input is rejected and retains the source lifetime observation.</summary>
    [Fact]
    public async Task OversizedReadySignalIsRejected()
    {
        LinkedLauncherProbe.RequireWindows();
        using var fixture = ApplicationProbe.Create();
        fixture.RequireLifetimeCustodyCapability();
        ManagedProcessStartResult result = await fixture.RunAsync("oversized", cancellationToken: TestContext.Current.CancellationToken);
        await WaitForApplicationLifetimeExitAsync(fixture.StatePath);
        Assert.Equal(ManagedProcessStartOutcome.InvalidReadySignal, result.Outcome);
    }

    /// <summary>Wrong identity and truncated EOF never authenticate a managed application.</summary>
    [Theory]
    [InlineData("ready-wrong-identity", 0, ManagedProcessStartOutcome.InvalidReadySignal)]
    [InlineData("ready-partial", 0, ManagedProcessStartOutcome.Ready)]
    [InlineData("ready-partial", 1, ManagedProcessStartOutcome.InvalidReadySignal)]
    [InlineData("exit", 0, ManagedProcessStartOutcome.ExitedBeforeReady)]
    public async Task ReadyIdentityAndPartialEofAreExact(string mode, int drop, ManagedProcessStartOutcome expected)
    {
        LinkedLauncherProbe.RequireWindows();
        using var fixture = ApplicationProbe.Create();
        using var environment = new ProtocolEnvironmentScope(
            ("CORE_TEST_PROBE_PARTIAL_DROP", drop.ToString(CultureInfo.InvariantCulture)),
            ("CORE_TEST_PROBE_EXIT_CODE", "7"));
        ManagedProcessStartResult result = await fixture.RunAsync(mode, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(expected, result.Outcome);
        if (mode == "exit")
        {
            Assert.Equal(7, result.ExitCode);
        }
    }

    /// <summary>The shared real child exercises the exact 128-character boundary and both adjacent values.</summary>
    [Theory]
    [InlineData(127)]
    [InlineData(128)]
    [InlineData(129)]
    public async Task ReadyLineBoundaryCannotAuthenticateOversizedIdentity(int characters)
    {
        LinkedLauncherProbe.RequireWindows();
        using var fixture = ApplicationProbe.Create();
        using var environment = new ProtocolEnvironmentScope(
            ("CORE_TEST_PROBE_OVERSIZE_CHARS", characters.ToString(CultureInfo.InvariantCulture)));
        ManagedProcessStartResult result = await fixture.RunAsync("oversized", cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(ManagedProcessStartOutcome.InvalidReadySignal, result.Outcome);
    }

    /// <summary>A failed final tree validation starts no process.</summary>
    [Fact]
    public async Task InvalidatedTreeLeaseFailsBeforeApplicationProcessStart()
    {
        LinkedLauncherProbe.RequireWindows();
        using var fixture = ApplicationProbe.Create();
        bool created = false;
        var hooks = new ManagedProcessStartHooks(AfterProcessCreation: () => created = true);
        ManagedProcessStartResult result = await fixture.RunAsync("ready", hooks, validForStart: false, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(ManagedProcessStartOutcome.StartFailed, result.Outcome);
        Assert.Null(result.ExitCode);
        Assert.False(created);
    }

    /// <summary>A synchronous post-create failure owns cleanup of the actual child.</summary>
    [Fact]
    public async Task PostCreateFailureTerminatesActualChild()
    {
        LinkedLauncherProbe.RequireWindows();
        using var fixture = ApplicationProbe.Create();
        var hooks = new ManagedProcessStartHooks(AfterProcessCreation: static () =>
            throw new InvalidOperationException("Injected post-create failure."));
        ManagedProcessStartResult result = await fixture.RunAsync("silent-wait", hooks, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(ManagedProcessStartOutcome.StartFailed, result.Outcome);
        Assert.NotNull(result.ExitCode);
    }

    /// <summary>The exact custom managed root and state path are arguments; handshake handles remain in the environment.</summary>
    [Fact]
    public async Task ExactCustomStatePathReachesManagedApplication()
    {
        LinkedLauncherProbe.RequireWindows();
        using var fixture = ApplicationProbe.Create();
        string arguments = fixture.PathFor("arguments.txt");
        using var environment = new ProtocolEnvironmentScope(("CORE_TEST_PROBE_ARGS_PATH", arguments));
        ManagedProcessStartResult result = await fixture.RunAsync("ready", cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(ManagedProcessStartOutcome.Ready, result.Outcome);
        Assert.Equal(
            new[] { "--managed-root", Path.GetFullPath(fixture.Root), "--state-path", Path.GetFullPath(fixture.StatePath) },
            await TestFiles.ReadLinesAsync(arguments, TestContext.Current.CancellationToken));
    }

    /// <summary>Expiry triggered after actual creation cleans the Job before returning a timeout.</summary>
    [Fact]
    public async Task ReadyTimeoutFailsBoundedly()
    {
        LinkedLauncherProbe.RequireWindows();
        using var fixture = ApplicationProbe.Create();
        using var expiry = new CancellationTokenSource();
        var hooks = new ManagedProcessStartHooks(AfterProcessCreation: expiry.Cancel, DeadlineSignal: expiry.Token);
        ManagedProcessStartResult result = await fixture.RunAsync("silent-wait", hooks, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(ManagedProcessStartOutcome.ReadyTimeout, result.Outcome);
        Assert.NotNull(result.ExitCode);
    }

    /// <summary>Caller cancellation after actual creation propagates only through the worker that owns cleanup.</summary>
    [Fact]
    public async Task CallerCancellationPropagatesAfterCreation()
    {
        LinkedLauncherProbe.RequireWindows();
        using var fixture = ApplicationProbe.Create();
        using var caller = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var hooks = new ManagedProcessStartHooks(AfterProcessCreation: caller.Cancel);
        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await fixture.RunAsync("silent-wait", hooks, cancellationToken: caller.Token));
    }

    /// <summary>Cancellation before lifetime acquisition starts no child.</summary>
    [Fact]
    public async Task CallerCancellationBeforeLifetimeAcquisitionStartsNoChild()
    {
        LinkedLauncherProbe.RequireWindows();
        using var fixture = ApplicationProbe.Create();
        using var caller = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        caller.Cancel();
        bool created = false;
        var hooks = new ManagedProcessStartHooks(AfterProcessCreation: () => created = true);
        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await fixture.RunAsync("ready", hooks, cancellationToken: caller.Token));
        Assert.False(created);
    }

    /// <summary>Expiry inside the final custody gate prevents native creation and preserves the timeout outcome.</summary>
    [Fact]
    public async Task ExpiryDuringFinalValidationPreventsCreation()
    {
        LinkedLauncherProbe.RequireWindows();
        using var fixture = ApplicationProbe.Create();
        using var expiry = new CancellationTokenSource();
        bool created = false;
        var hooks = new ManagedProcessStartHooks(
            BeforeStartValidation: _ => expiry.Cancel(),
            AfterProcessCreation: () => created = true,
            DeadlineSignal: expiry.Token);
        ManagedProcessStartResult result = await fixture.RunAsync("ready", hooks, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(ManagedProcessStartOutcome.ReadyTimeout, result.Outcome);
        Assert.False(created);
    }

    /// <summary>An uncertain kill remains unconfirmed even after Job cleanup can observe an empty tree.</summary>
    [Fact]
    public async Task KillFailureReturnsUnconfirmedTermination()
    {
        LinkedLauncherProbe.RequireWindows();
        using var fixture = ApplicationProbe.Create();
        using var expiry = new CancellationTokenSource();
        var hooks = new ManagedProcessStartHooks(AfterProcessCreation: expiry.Cancel, DeadlineSignal: expiry.Token);
        var termination = new ManagedProcessTermination(new FailingTerminationOperations());
        ManagedProcessStartResult result = await fixture.RunAsync("silent-wait", hooks, termination: termination, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(ManagedProcessStartOutcome.TerminationUnconfirmed, result.Outcome);
        Assert.Null(result.ExitCode);
    }

    /// <summary>A READY ceiling is always a positive explicit product parameter.</summary>
    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    public void NonpositiveReadyCeilingIsRejected(int maximum)
    {
        using var workspace = TestWorkspace.Create();
        ArgumentOutOfRangeException exception = Assert.Throws<ArgumentOutOfRangeException>(() =>
            new AnonymousPipeManagedApplicationProcess(TransportFixture.Descriptor, maximum,
                workspace.GetPath("unused-state.json"), LinkedLauncherProbe.Protocol.JobNamePrefix));
        Assert.Equal("maximumReadyLineCharacters", exception.ParamName);
    }

    /// <summary>Every positive READY ceiling is accepted without widening the caller's chosen value.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(127)]
    [InlineData(128)]
    [InlineData(129)]
    public void ExplicitReadyCeilingIsAccepted(int maximum)
    {
        using var workspace = TestWorkspace.Create();
        _ = new AnonymousPipeManagedApplicationProcess(TransportFixture.Descriptor, maximum,
            workspace.GetPath("unused-state.json"), LinkedLauncherProbe.Protocol.JobNamePrefix);
    }

    /// <summary>The supervised start rejects zero and negative physical budgets before a lifetime can be acquired.</summary>
    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    public async Task NonpositiveReadyDeadlineIsRejected(long ticks)
    {
        using var workspace = TestWorkspace.Create();
        using var lease = new TransportFixture.ExecutableLease("unused.exe", workspace.RootPath);
        var process = new AnonymousPipeManagedApplicationProcess(TransportFixture.Descriptor, TransportFixture.ApplicationReadyCharacters,
            workspace.GetPath("unused-state.json"), LinkedLauncherProbe.Protocol.JobNamePrefix);
        ArgumentOutOfRangeException exception = await Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () =>
            await process.StartUntilReadyAsync(workspace.RootPath, TransportFixture.Version, lease,
                TimeSpan.FromTicks(ticks), TestContext.Current.CancellationToken));
        Assert.Equal("readyDeadline", exception.ParamName);
    }

    private static async Task WaitForApplicationLifetimeExitAsync(string statePath)
    {
        ManagedLifetimeProtocol protocol = LinkedLauncherProbe.Protocol;
        long startTimestamp = TimeProvider.System.GetTimestamp();
        ManagedProcessLifetimeStatus status;
        while ((status = ManagedProcessLifetimeLease.GetStatus(protocol, statePath,
                   ManagedProcessLifetimeKind.Application)) != ManagedProcessLifetimeStatus.Exited &&
               TimeProvider.System.GetElapsedTime(startTimestamp) < TimeSpan.FromMilliseconds(10_000))
        {
            await Task.Delay(25, TestContext.Current.CancellationToken);
        }
        Assert.Equal(ManagedProcessLifetimeStatus.Exited, status);
    }



    private sealed class ApplicationProbe : IDisposable
    {
        private readonly ProbeFiles _files;
        private ApplicationProbe(TestWorkspace workspace, string executable)
        {
            _files = new(workspace, executable);
        }
        internal string Root => _files.Workspace.RootPath;
        internal string StatePath => Path.Combine(Root, "state", "custom state.json");
        internal string PathFor(string path) => _files.Workspace.GetPath(path);
        internal static ApplicationProbe Create()
        {
            TestWorkspace workspace = TestWorkspace.Create();
            try { return new(workspace, ProcessProbe.CopyAndRename(workspace, "Fixture")); }
            catch { workspace.Dispose(); throw; }
        }

        internal void RequireLifetimeCustodyCapability() =>
            WindowsCustodyCapability.RequireFile(Path.GetDirectoryName(StatePath)!);

        internal async ValueTask<ManagedProcessStartResult> RunAsync(
            string mode,
            ManagedProcessStartHooks? hooks = null,
            bool validForStart = true,
            IManagedProcessTermination? termination = null,
            CancellationToken cancellationToken = default)
        {
            using var environment = new ProtocolEnvironmentScope(("CORE_TEST_PROBE_MODE", mode));
            using var lease = new TransportFixture.ExecutableLease(_files.Executable, Path.GetDirectoryName(_files.Executable)!, validForStart);
            ManagedProcessStartHooks effective = (hooks ?? new()) with
            {
                BeforeStartValidation = info =>
                {
                    info.CreateNoWindow = true;
                    hooks?.BeforeStartValidation?.Invoke(info);
                },
            };
            var process = new AnonymousPipeManagedApplicationProcess(TransportFixture.Descriptor, TransportFixture.ApplicationReadyCharacters,
                StatePath, LinkedLauncherProbe.Protocol.JobNamePrefix, termination ?? ManagedProcessTermination.Instance, effective);
            return await process.StartUntilReadyAsync(Root, TransportFixture.Version, lease,
                TimeSpan.FromSeconds(5), cancellationToken == default
                    ? TestContext.Current.CancellationToken : cancellationToken);
        }

        public void Dispose() => _files.Workspace.Dispose();

        private sealed record ProbeFiles(TestWorkspace Workspace, string Executable);
    }

    private sealed class FailingTerminationOperations : IManagedProcessTerminationOperations
    {
        public bool HasExited(Process process) => false;
        public void Kill(Process process)
        {
            process.Kill(entireProcessTree: true);
            throw new Win32Exception("Injected kill failure.");
        }
        public bool WaitForExit(Process process, TimeSpan timeout) =>
            throw new InvalidOperationException("A failed kill cannot be followed by a wait.");
        public int GetExitCode(Process process) => process.ExitCode;
    }
}
