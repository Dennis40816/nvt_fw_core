// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Diagnostics;
using System.IO.Pipes;
using System.Reflection;
using Microsoft.Win32.SafeHandles;
using Nvt.Core.Launcher.Contracts;
using Nvt.Core.Launcher.Coordination;
using Nvt.Core.Launcher.Transport;
using Nvt.Core.TestSupport;
using Nvt.Core.Tests.Processes;
using Xunit;

namespace Nvt.Core.Tests.Launcher.Transport;

/// <summary>Guards shared composition and the launcher adapter's final creation boundary.</summary>
[Collection(ProcessSerialCollection.Name)]
public sealed class AnonymousPipeProcessStartTests
{
    private const string JobNamePrefix = @"Local\CoreFixture.ManagedTree";

    /// <summary>The shared implementation remains an internal static owner with internal entry points.</summary>
    [Fact]
    public void SharedOwnerIsInternal()
    {
        Type owner = typeof(AnonymousPipeProcessStart);
        Assert.True(owner.IsNotPublic && owner.IsAbstract && owner.IsSealed);
        Assert.All(owner.GetTypeInfo().DeclaredMethods, method => Assert.True(method.IsAssembly));
        MethodInfo start = owner.GetTypeInfo().DeclaredMethods.Single(method => method.Name == "Start");
        Assert.Equal(typeof(void), start.ReturnType);
        ParameterInfo output = start.GetParameters()[^1];
        Assert.True(output.IsOut);
        Assert.Equal(typeof(Process).MakeByRefType(), output.ParameterType);
    }

    /// <summary>Expiry in either final validation stage prevents creation and releases the local pipe handle.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LauncherExpiryDuringFinalValidationPreventsCreation(bool expireInLease)
    {
        using var workspace = TestWorkspace.Create();
        using var expiry = new CancellationTokenSource();
        var trace = new List<string>();
        using var handle = new LocalHandle();
        bool created = false;
        using var lease = new ProbeLease(ProcessProbe.Executable, workspace.RootPath, () =>
        {
            trace.Add("validate");
            expiry.Cancel();
            return true;
        });
        var hooks = new ManagedProcessStartHooks(info =>
        {
            handle.Capture(info.Environment[TransportFixture.Names.LauncherReadyHandle]);
            trace.Add("before");
            if (!expireInLease) { expiry.Cancel(); }
        }, () => created = true, expiry.Token);
        LauncherProcessStartResult result = await RunLauncherAsync(workspace, lease, hooks, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(LauncherProcessStartOutcome.ReadyTimeout, result.Outcome);
        Assert.Null(result.ExitCode);
        Assert.False(created);
        string[] expected = expireInLease ? ["before", "validate"] : ["before"];
        Assert.Equal(expected, trace);
        handle.AssertReleased();
    }

    /// <summary>Refusal and faults at both validation stages preserve failure without invoking creation hooks.</summary>
    [Theory]
    [InlineData("refused")]
    [InlineData("hook-fault")]
    [InlineData("lease-fault")]
    public async Task LauncherValidationFailureReleasesLocalHandle(string failure)
    {
        using var workspace = TestWorkspace.Create();
        using var handle = new LocalHandle();
        bool created = false;
        int validations = 0;
        using var lease = new ProbeLease(ProcessProbe.Executable, workspace.RootPath, () =>
        {
            validations++;
            if (failure == "lease-fault") { throw new InvalidOperationException("Injected validation fault."); }
            return false;
        });
        var hooks = new ManagedProcessStartHooks(info =>
        {
            handle.Capture(info.Environment[TransportFixture.Names.LauncherReadyHandle]);
            if (failure == "hook-fault") { throw new InvalidOperationException("Injected hook fault."); }
        }, () => created = true);
        LauncherProcessStartResult result = await RunLauncherAsync(workspace, lease, hooks, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(LauncherProcessStartOutcome.StartFailed, result.Outcome);
        Assert.Null(result.ExitCode);
        Assert.False(created);
        Assert.Equal(failure == "hook-fault" ? 0 : 1, validations);
        handle.AssertReleased();
    }

    /// <summary>Post-create fault, expiry and cancellation retain actual child ownership before any throwing hook.</summary>
    [Theory]
    [InlineData("fault")]
    [InlineData("expiry")]
    [InlineData("cancellation")]
    public async Task LauncherPostCreateFailureTerminatesActualChild(string failure)
    {
        if (!OperatingSystem.IsWindows()) { Assert.Skip("Requires Windows managed lifetime acquisition."); }
        using var workspace = TestWorkspace.Create();
        using var caller = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        using var expiry = new CancellationTokenSource();
        using var lease = new ProbeLease(ProcessProbe.Executable, workspace.RootPath);
        var termination = new RecordingTermination();
        var trace = new List<string>();
        using var handle = new LocalHandle();
        Action after = failure switch
        {
            "expiry" => expiry.Cancel,
            "cancellation" => caller.Cancel,
            _ => static () => throw new InvalidOperationException("Injected post-create fault."),
        };
        var hooks = new ManagedProcessStartHooks(info =>
        {
            handle.Capture(info.Environment[TransportFixture.Names.LauncherReadyHandle]);
            info.CreateNoWindow = true;
            trace.Add("before");
        }, () =>
        {
            handle.AssertReleased();
            trace.Add("after");
            after();
        }, expiry.Token);
        if (failure == "cancellation")
        {
            _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
                await RunLauncherAsync(workspace, lease, hooks, termination, cancellationToken: caller.Token));
        }
        else
        {
            LauncherProcessStartResult result = await RunLauncherAsync(workspace, lease, hooks, termination, cancellationToken: TestContext.Current.CancellationToken);
            Assert.Equal(failure == "expiry" ? LauncherProcessStartOutcome.ReadyTimeout :
                LauncherProcessStartOutcome.StartFailed, result.Outcome);
            Assert.NotNull(result.ExitCode);
        }
        Assert.Equal<string>(["before", "after", "terminate"], trace.Concat(termination.Trace));
        Assert.True(termination.ExitConfirmed);
        handle.AssertReleased();
    }

    /// <summary>All callers preserve full argv and window flags, while each retains its own working directory.</summary>
    [Fact]
    public async Task CallersPreserveExactStartInfo()
    {
        if (!OperatingSystem.IsWindows()) { Assert.Skip("Requires Windows managed lifetime acquisition."); }
        using var workspace = TestWorkspace.Create();
        string root = Path.Combine(workspace.RootPath, "managed root/../managed root");
        string state = Path.Combine(workspace.RootPath, "state/../state/custom state.json");
        string relativeRoot = Path.GetRelativePath(Environment.CurrentDirectory, root);
        string relativeState = Path.GetRelativePath(Environment.CurrentDirectory, state);
        using var lease = new ProbeLease(ProcessProbe.Executable, workspace.RootPath);
        ProcessStartInfo? applicationInfo = null;
        var appHooks = new ManagedProcessStartHooks(info =>
        {
            applicationInfo = info;
            throw new InvalidOperationException("Capture without creation.");
        });
        var application = new AnonymousPipeManagedApplicationProcess(TransportFixture.Descriptor, 128,
            relativeState, JobNamePrefix, ManagedProcessTermination.Instance, appHooks);
        ManagedProcessStartResult app = await application.StartUntilReadyAsync(relativeRoot,
            TransportFixture.Version, lease, TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.Equal(ManagedProcessStartOutcome.StartFailed, app.Outcome);
        ProcessStartInfo? launcherInfo = null;
        LauncherProcessStartResult launcher = await RunLauncherAsync(workspace, lease,
            new(info =>
            {
                launcherInfo = info;
                throw new InvalidOperationException("Capture without creation.");
            }), managedRoot: relativeRoot, statePath: relativeState, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(LauncherProcessStartOutcome.StartFailed, launcher.Outcome);
        AssertStartInfo(Assert.IsType<ProcessStartInfo>(applicationInfo), lease.ExecutablePath,
            lease.WorkingDirectory, Path.GetFullPath(root), Path.GetFullPath(state));
        AssertStartInfo(Assert.IsType<ProcessStartInfo>(launcherInfo), lease.ExecutablePath,
            lease.WorkingDirectory, Path.GetFullPath(root), Path.GetFullPath(state));
        ProcessStartInfo bootstrapInfo = BootstrapStartInfo(root, state, lease.ExecutablePath);
        AssertStartInfo(bootstrapInfo, lease.ExecutablePath, Path.GetFullPath(root),
            Path.GetFullPath(root), Path.GetFullPath(state));
    }

    /// <summary>Composition of admitted Bootstrap authority needs no native start or new production hook.</summary>
    [Fact]
    public void BootstrapCompositionPreservesAdmittedAuthority()
    {
        using var environment = new ProtocolEnvironmentScope((TransportFixture.Names.BootstrapAdmissionHandle, null));
        using var workspace = TestWorkspace.Create();
        string root = Path.Combine(workspace.RootPath, "root/../root");
        string state = Path.Combine(workspace.RootPath, "state/../state/custom.json");
        ProcessStartInfo info = BootstrapStartInfo(root, state, ProcessProbe.Executable);
        AssertStartInfo(info, ProcessProbe.Executable, Path.GetFullPath(root),
            Path.GetFullPath(root), Path.GetFullPath(state));
        Assert.NotNull(info.Environment[TransportFixture.Names.BootstrapIdentity]);
        Assert.False(info.Environment.ContainsKey(TransportFixture.Names.BootstrapAdmissionHandle));
    }

    /// <summary>Application state normalization precedes validation of the injected termination owner.</summary>
    [Fact]
    public void ApplicationNormalizesStateDuringConstruction()
    {
        _ = Assert.Throws<ArgumentException>(() => new AnonymousPipeManagedApplicationProcess(
            TransportFixture.Descriptor, 128, "\0", JobNamePrefix, null!));
    }

    /// <summary>Launcher state normalization remains in each start, before executable composition.</summary>
    [Fact]
    public async Task LauncherNormalizesStateDuringStart()
    {
        if (!OperatingSystem.IsWindows()) { Assert.Skip("Requires Windows managed lifetime acquisition."); }
        using var workspace = TestWorkspace.Create();
        using var lease = new ProbeLease(ProcessProbe.Executable, workspace.RootPath);
        _ = await Assert.ThrowsAsync<ArgumentException>(async () =>
            await RunLauncherAsync(workspace, lease,
                new(static _ => throw new InvalidOperationException("Composition must not begin.")), statePath: "\0", cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>Both adapters still read executable authority before normalizing a malformed managed root.</summary>
    [Fact]
    public async Task ExecutableAccessPrecedesManagedRootNormalization()
    {
        if (!OperatingSystem.IsWindows()) { Assert.Skip("Requires Windows managed lifetime acquisition."); }
        using var workspace = TestWorkspace.Create();
        using var lease = new ThrowingExecutableLease();
        var application = new AnonymousPipeManagedApplicationProcess(TransportFixture.Descriptor, 128,
            workspace.GetPath("state.json"), JobNamePrefix);
        ManagedProcessStartResult app = await application.StartUntilReadyAsync("\0", TransportFixture.Version,
            lease, TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.Equal(ManagedProcessStartOutcome.StartFailed, app.Outcome);
        LauncherProcessStartResult launcher = await RunLauncherAsync(workspace, lease, new(), managedRoot: "\0", cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(LauncherProcessStartOutcome.StartFailed, launcher.Outcome);
    }

    private static async Task<LauncherProcessStartResult> RunLauncherAsync(
        TestWorkspace workspace, IManagedExecutableLaunchLease lease, ManagedProcessStartHooks hooks,
        IManagedProcessTermination? termination = null, string? managedRoot = null, string? statePath = null,
        CancellationToken cancellationToken = default)
    {
        if (!OperatingSystem.IsWindows()) { Assert.Skip("Requires Windows contained creation and Job supervision."); }
        using var pipe = new AnonymousPipeServerStream(PipeDirection.In, HandleInheritability.None);
        string duplicate = WindowsPipeHandles.DuplicateClient(pipe);
        using var environment = new ProtocolEnvironmentScope(
            (TransportFixture.Names.BootstrapAdmissionHandle, duplicate), ("CORE_TEST_PROBE_MODE", "silent-wait"));
        using BootstrapAdmissionSignal admission = BootstrapAdmissionSignal.Capture(TransportFixture.Names);
        pipe.DisposeLocalCopyOfClientHandle();
        using var process = new AnonymousPipeManagedLauncherProcess(TransportFixture.Descriptor, 4096, 128,
            JobNamePrefix, termination ?? ManagedProcessTermination.Instance, admission, hooks);
        try
        {
            return await process.StartUntilReadyAsync(managedRoot ?? workspace.RootPath,
                statePath ?? workspace.GetPath("state.json"), TransportFixture.Launcher(), lease,
                TimeSpan.FromSeconds(5), cancellationToken);
        }
        finally
        {
            process.Dispose();
            using var reader = new StreamReader(pipe);
            using var watchdog = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
            watchdog.CancelAfter(ProcessProbe.FixtureBound);
            Assert.Null(await reader.ReadLineAsync(watchdog.Token));
        }
    }

    private static ProcessStartInfo BootstrapStartInfo(string root, string state, string executable)
    {
        var handoff = new StableLauncherHandoff(TransportFixture.Descriptor, 200_000_000, 128,
            JobNamePrefix, root, state, TimeSpan.FromMilliseconds(500));
        ManagedImmutableBootstrapIdentity identity = ManagedImmutableBootstrapIdentity.Create(
            TransportFixture.Descriptor, TransportFixture.Descriptor.BootstrapExecutableFileName, 1, new string('a', 64));
        // Inspect the existing private composition boundary; Bootstrap protocol remains owned by handoff.
        MethodInfo method = typeof(StableLauncherHandoff).GetTypeInfo().DeclaredMethods.Single(
            candidate => candidate.Name == "CreateBootstrapStartInfo");
        return Assert.IsType<ProcessStartInfo>(method.Invoke(handoff, [executable, Path.GetFullPath(root), null, null, null, identity]));
    }

    private static void AssertStartInfo(ProcessStartInfo info, string executable, string directory,
        string root, string state)
    {
        Assert.Equal(executable, info.FileName);
        Assert.Equal(directory, info.WorkingDirectory);
        Assert.Equal(new[] { "--managed-root", root, "--state-path", state }, info.ArgumentList);
        Assert.Empty(info.Arguments);
        Assert.False(info.UseShellExecute);
        Assert.False(info.CreateNoWindow);
        Assert.Equal(ProcessWindowStyle.Normal, info.WindowStyle);
    }

    // Windows can give a closed handle number to another object, so the check holds the original pipe object.
    private sealed class LocalHandle : IDisposable
    {
        private string? _value;
        private SafeFileHandle? _original;

        internal void Capture(string? value)
        {
            Assert.NotNull(value);
            _value = value;
            _original = WindowsPipeHandles.Retain(value);
        }

        internal void AssertReleased()
        {
            Assert.NotNull(_value);
            Assert.NotNull(_original);
            Assert.False(WindowsPipeHandles.IsSameObject(_value, _original));
        }

        public void Dispose() => _original?.Dispose();
    }

    private sealed record ProbeLease(string ExecutablePath, string WorkingDirectory, Func<bool>? Validate = null)
        : IManagedExecutableLaunchLease
    {
        public bool TryValidateForStart() => Validate?.Invoke() ?? true;
        public void Dispose() { }
    }

    private sealed class ThrowingExecutableLease : IManagedExecutableLaunchLease
    {
        public string ExecutablePath => throw new InvalidOperationException("Executable access wins path errors.");
        public string WorkingDirectory => throw new NotSupportedException("Executable must be read first.");
        public bool TryValidateForStart() => throw new NotSupportedException("Creation must not begin.");
        public void Dispose() { }
    }

    private sealed class RecordingTermination : IManagedProcessTermination
    {
        // The start worker writes; assertions read only after its completion.
        internal List<string> Trace { get; } = [];
        internal bool ExitConfirmed { get; private set; }
        public ManagedProcessTerminationResult ConfirmExited(Process process)
        {
            Trace.Add("terminate");
            ManagedProcessTerminationResult result = ManagedProcessTermination.Instance.ConfirmExited(process);
            ExitConfirmed = result.IsExitConfirmed && process.HasExited;
            return result;
        }
    }
}
