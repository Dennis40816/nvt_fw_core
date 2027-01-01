// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO.Pipes;
using Nvt.Core.Launcher.Coordination;
using Nvt.Core.Launcher.Transport;
using Nvt.Core.Processes;
using Nvt.Core.TestSupport;
using Nvt.Core.Tests.Processes;
using Xunit;

namespace Nvt.Core.Tests.Launcher.Transport;

/// <summary>Owns bootstrap receipts, independent exit observers, and the workspace cleanup order.</summary>
internal sealed class BootstrapLaunchTestLifetime(IManagedProcessTermination? observerTermination = null) : IAsyncDisposable
{
    // Guard: the test body and xUnit teardown serialize access; workers never mutate these collections.
    private readonly List<ImmutableBootstrapProcessLaunch> _launches = [];
    private readonly List<Process> _processes = [];
    private readonly List<Process> _observers = [];
    private readonly List<Exception> _observationFailures = [];
    private readonly IManagedProcessTermination _observerTermination = observerTermination ?? ManagedProcessTermination.Instance;
    private Task? _disposal;

    internal TestWorkspace Workspace { get; } = TestWorkspace.Create();
    internal static ManagedLifetimeProtocol Protocol { get; } = new(TransportFixture.Names, @"Local\CoreFixture.ManagedTree");

    public ValueTask DisposeAsync() => new(_disposal ??= DisposeCoreAsync());

    private async Task DisposeCoreAsync()
    {
        try
        {
            List<Exception> failures = [.. _observationFailures];
            // Start every cleanup before waiting for any of them.
            List<Task> started = [];
            foreach (ImmutableBootstrapProcessLaunch launch in _launches)
            {
                Exception? failure = Record.Exception(launch.Dispose);
                if (failure is not null) { failures.Add(failure); }
                started.Add(launch.CleanupCompletion);
            }
            Task? cleanups = null;
            Exception? cleanupFailure = await Record.ExceptionAsync(async () =>
            {
                Task combined = Task.WhenAll(started);
                cleanups = combined;
                await SignalWait.WaitAsync(combined, $"bootstrap cleanup before deleting workspace {Workspace.RootPath}",
                    cancellationToken: TestContext.Current.CancellationToken);
            });
            // The combined task keeps every cleanup fault; a timeout has no task fault.
            if (cleanupFailure is not null) { failures.Add(cleanups?.Exception ?? cleanupFailure); }
            foreach (Process observer in _observers)
            {
                Exception? failure = await Record.ExceptionAsync(() => ConfirmExitAsync(observer));
                if (failure is not null) { failures.Add(failure); }
            }
            if (failures.Count != 0)
            {
                throw new AggregateException($"Bootstrap cleanup failed; retained workspace: {Workspace.RootPath}", failures);
            }
            await Workspace.DisposeAsync();
        }
        finally
        {
            foreach (Process observer in _observers) { observer.Dispose(); }
            foreach (Process process in _processes) { process.Dispose(); }
        }
    }

    private async Task ConfirmExitAsync(Process observer)
    {
        Task<ManagedProcessTerminationResult> confirmation = Task.Run(() => _observerTermination.ConfirmExited(observer));
        await SignalWait.WaitAsync(confirmation,
            $"process {observer.Id} exit before deleting workspace {Workspace.RootPath}");
        Assert.True((await confirmation).IsExitConfirmed,
            $"Could not confirm process {observer.Id} exit; retained workspace: {Workspace.RootPath}");
    }

    private ImmutableBootstrapProcessLaunch TrackLaunch(ImmutableBootstrapProcessLaunch launch)
    {
        _launches.Add(launch);
        return launch;
    }

    internal Process TrackProcess(Process process)
    {
        _processes.Add(process);
        try
        {
            // An already-exited receipt cannot become live again. Otherwise pin an independent native handle
            // before handing the original Process to a launch that will dispose it.
            if (!process.HasExited)
            {
                Process observer = Process.GetProcessById(process.Id);
                try
                {
                    _ = observer.SafeHandle;
                    _observers.Add(observer);
                }
                catch
                {
                    observer.Dispose();
                    throw;
                }
            }
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or Win32Exception)
        {
            // Recheck the original receipt: a race with exit is safe, any other observation failure retains the workspace.
            try { if (process.HasExited) { return process; } }
            catch (Exception recheck) when (recheck is InvalidOperationException or Win32Exception)
            {
                _observationFailures.Add(recheck);
            }
            _observationFailures.Add(exception);
            // Tracking failed before ownership could transfer to a launch; rescue the original receipt.
            _observers.Add(process);
            throw;
        }
        return process;
    }

    internal async Task<int> TrackDescendantAsync(string marker, CancellationToken cancellationToken)
    {
        int id = await ProcessMarkerWaiter.WaitAsync(marker, cancellationToken);
        Process process;
        try { process = Process.GetProcessById(id); }
        catch (ArgumentException)
        {
            // The descendant exited before its marker was observed; no live process remains to track.
            return id;
        }
        _ = TrackProcess(process);
        return id;
    }

    internal async Task TerminateProcessAsync(int id)
    {
        if (id == 0) { return; }
        Process? observer = _observers.Find(value => value.Id == id);
        if (observer is not null) { await ConfirmExitAsync(observer); }
    }

    internal ImmutableBootstrapProcessLaunch CreateBootstrapLaunch(
        Process process, AnonymousPipeServerStream admissionPipe, string root,
        IManagedProcessTermination? termination = null) =>
        CreateBootstrapLaunch(Task.FromResult<Process?>(process), admissionPipe, root, termination);

    internal ImmutableBootstrapProcessLaunch CreateBootstrapLaunch(
        Task<Process?> startTask, AnonymousPipeServerStream admissionPipe, string root,
        IManagedProcessTermination? termination = null)
    {
        ManagedProcessLifetimeLease? lifetime = null;
        BootstrapStartAuthorization? gate = null;
        try
        {
            lifetime = Acquire(Path.Combine(root, "state.json"));
            gate = new BootstrapStartAuthorization(TransportFixture.Names);
            var launch = new ImmutableBootstrapProcessLaunch(startTask, admissionPipe, gate, lifetime,
                termination ?? ManagedProcessTermination.Instance, TimeSpan.FromMilliseconds(500));
            // The receipt owns both from here.
            gate = null;
            lifetime = null;
            return TrackLaunch(launch);
        }
        finally
        {
            gate?.Dispose();
            lifetime?.Dispose();
        }
    }

    internal ImmutableBootstrapProcessLaunch StartBootstrapTree(
        string root, string marker, string behavior, out AnonymousPipeClientStream client,
        out int processId, int exitCode = 0)
    {
        ImmutableBootstrapProcessLaunch launch = StartBootstrapTreeCore(root, marker, behavior, true,
            out AnonymousPipeClientStream? created, out processId, exitCode);
        client = created ?? throw new InvalidOperationException("Bootstrap admission writer was not created.");
        return TrackLaunch(launch);
    }

    internal ImmutableBootstrapProcessLaunch StartBootstrapTreeWithoutAdmissionWriter(
        string root, string marker, string behavior, out int processId) =>
        TrackLaunch(StartBootstrapTreeCore(root, marker, behavior, false, out _, out processId, 0));

    private ImmutableBootstrapProcessLaunch StartBootstrapTreeCore(
        string root, string marker, string behavior, bool provideWriter,
        out AnonymousPipeClientStream? client, out int processId, int exitCode)
    {
        _ = Directory.CreateDirectory(Path.GetDirectoryName(marker)!);
        ManagedProcessLifetimeLease? lifetime = null;
        AnonymousPipeServerStream? pipe = null;
        BootstrapStartAuthorization? gate = null;
        AnonymousPipeClientStream? writer = null;
        try
        {
            lifetime = Acquire(Path.Combine(root, "bootstrap-state.json"));
            pipe = new AnonymousPipeServerStream(PipeDirection.In, HandleInheritability.None);
            gate = new BootstrapStartAuthorization(TransportFixture.Names);
            if (provideWriter)
            {
                writer = new AnonymousPipeClientStream(PipeDirection.Out, WindowsPipeHandles.DuplicateClient(pipe));
            }
            pipe.DisposeLocalCopyOfClientHandle();
            ProcessStartInfo info = ProcessProbe.Create(behavior);
            info.Environment["CORE_TEST_PROBE_TREE_MARKER"] = marker;
            info.Environment["CORE_TEST_PROBE_EXIT_CODE"] = exitCode.ToString(CultureInfo.InvariantCulture);
            // This BCL fixture proves parent receipt and Job behavior; linked capture tests
            // separately exercise Core capture and disposal inside the child.
            info.Environment[TransportFixture.Names.LifetimeJob] = lifetime.JobName;
            Process process = TrackProcess(ProcessLaunchGate.StartContained(info, [],
                static () => true) ?? throw new InvalidOperationException("Bootstrap tree probe did not start."));
            processId = process.Id;
            var launch = new ImmutableBootstrapProcessLaunch(Task.FromResult<Process?>(process), pipe, gate, lifetime,
                ManagedProcessTermination.Instance, TimeSpan.FromMilliseconds(500));
            // The receipt owns these resources from here; the caller owns the writer.
            pipe = null;
            gate = null;
            lifetime = null;
            client = writer;
            writer = null;
            return launch;
        }
        finally
        {
            writer?.Dispose();
            pipe?.Dispose();
            gate?.Dispose();
            lifetime?.Dispose();
        }
    }

    internal static ManagedProcessLifetimeLease Acquire(string state) =>
        ManagedProcessLifetimeLease.TryAcquire(Protocol, state, ManagedProcessLifetimeKind.Bootstrap)
        ?? throw new InvalidOperationException("Bootstrap lifetime was not acquired.");

    internal Process StartSilentProbe(string root)
    {
        ProcessStartInfo info = ProcessProbe.Create("silent-wait");
        info.Environment["CORE_TEST_PROBE_MARKER"] = Path.Combine(root, "silent-probe");
        // Ten minutes is deliberately much longer than SignalWait's 30-second watchdog.
        info.Environment["CORE_TEST_PROBE_WAIT_MS"] = "600000";
        return TrackProcess(ProcessLaunchGate.StartContained(info, [], static () => true)
            ?? throw new InvalidOperationException("Silent probe did not start."));
    }

    internal static async Task<string> DescribeAdmissionCancellationFailureAsync(
        Process observer, ImmutableBootstrapAdmissionResult result, bool exitedAtResult,
        long started, long cancelledAt, TimeSpan returnedAt, TimeSpan sampledAt, TaskStatus cleanupStatus)
    {
        string wait = "not needed: exited at result sample";
        if (!exitedAtResult)
        {
            using var observation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
            try
            {
                await SignalWait.WaitAsync(observer.WaitForExitAsync(observation.Token),
                    "failed bootstrap admission: held process exit", cancellationToken: observation.Token);
                wait = "exit observed after result";
            }
            catch (Exception exception) when (exception is TimeoutException or OperationCanceledException or InvalidOperationException or Win32Exception)
            {
                wait = $"{exception.GetType().Name}: {exception.Message}";
            }
            finally
            {
                await observation.CancelAsync();
            }
        }
        bool exitedAfter = observer.HasExited;
        TimeSpan observedAt = exitedAtResult ? sampledAt : TimeProvider.System.GetElapsedTime(started);
        string exitCode = exitedAfter ? observer.ExitCode.ToString(CultureInfo.InvariantCulture) : "unavailable";
        string cancelled = cancelledAt == 0 ? "not observed at result sample" :
            TimeProvider.System.GetElapsedTime(started, cancelledAt).ToString("c", CultureInfo.InvariantCulture);
        string paths = result.Outcome != ImmutableBootstrapAdmissionOutcome.TerminationUnconfirmed ? "not applicable" :
            result.ExitCode == 19 ? "MapExitBeforeAdmission: reported exit 19" :
            "cleanup returned false (tree or root unconfirmed); cleanup observation timed out; total observation budget exhausted";
        return $"Expected HealthUnavailable; returned {result}; result.ExitCode={result.ExitCode?.ToString(CultureInfo.InvariantCulture) ?? "null"}.\n" +
            $"Unconfirmed candidates: {paths}. Cleanup task at result sample={cleanupStatus}.\n" +
            $"Held process {observer.Id}: HasExited at result sample={exitedAtResult} (sample={sampledAt:c}); " +
            $"HasExited afterwards={exitedAfter}; observed process ExitCode={exitCode}; {wait}.\n" +
            $"Monotonic times from before CancelAfter: cancel callback={cancelled}; result={returnedAt:c}; " +
            $"{(exitedAfter ? "exit observed" : "last observation")}={observedAt:c}. " +
            "Samples are observations, not the OS exit instant; cleanup branch and scheduling are not exposed.";
    }

    internal sealed class ControlledTermination : IManagedProcessTermination
    {
        internal SignalWait Entered { get; } = new("bootstrap cleanup entered");
        internal SignalWait Release { get; } = new("release bootstrap cleanup");

        public ManagedProcessTerminationResult ConfirmExited(Process process)
        {
            Entered.Set();
            TaskBlock.UntilComplete(Release.WaitAsync());
            return ManagedProcessTermination.Instance.ConfirmExited(process);
        }
    }

    internal sealed class UnconfirmedTermination : IManagedProcessTermination
    {
        public ManagedProcessTerminationResult ConfirmExited(Process process) => ManagedProcessTerminationResult.Unconfirmed;
    }
}
