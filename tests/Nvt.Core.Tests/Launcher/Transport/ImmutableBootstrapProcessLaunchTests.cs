// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.ComponentModel;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO.Pipes;
using System.Text;
using Nvt.Core.Launcher.Coordination;
using Nvt.Core.Launcher.Transport;
using Nvt.Core.Processes;
using Nvt.Core.TestSupport;
using Nvt.Core.Tests.Processes;
using Xunit;

namespace Nvt.Core.Tests.Launcher.Transport;

/// <summary>Ports parent-side immutable admission, completion, and actual Windows Job cleanup assertions.</summary>
[Collection(ProcessSerialCollection.Name)]
public sealed class ImmutableBootstrapProcessLaunchTests : IAsyncLifetime
{
    // Guard: xUnit serializes each test instance and cleanup; background workers do not access these owners.
    private readonly TestWorkspace _workspace = TestWorkspace.Create();
    private readonly List<ImmutableBootstrapProcessLaunch> _launches = [];
    private readonly List<Process> _processes = [];

    /// <summary>Each test owns its workspace and process receipts.</summary>
    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    /// <summary>xUnit retains body failures alongside cleanup failures; a failed wait retains the workspace.</summary>
    public async ValueTask DisposeAsync()
    {
        await SignalWait.WaitAsync(Task.WhenAll(_launches.Select(BeginCleanupAsync)),
            $"bootstrap cleanup before deleting workspace {_workspace.RootPath}");
        foreach (Process process in _processes)
        {
            _ = ManagedProcessTermination.Instance.ConfirmExited(process);
            process.Dispose();
        }
        await _workspace.DisposeAsync();
    }

    private static Task BeginCleanupAsync(ImmutableBootstrapProcessLaunch launch)
    {
        launch.Dispose();
        return launch.CleanupCompletion;
    }

    private ImmutableBootstrapProcessLaunch TrackLaunch(ImmutableBootstrapProcessLaunch launch)
    {
        _launches.Add(launch);
        return launch;
    }

    private Process TrackProcess(Process process)
    {
        _processes.Add(process);
        return process;
    }

    private static readonly ImmutableBootstrapWaitBudget _admissionBudget = new(TimeSpan.FromSeconds(5), TimeSpan.FromMilliseconds(5_500));
    private static readonly ImmutableBootstrapWaitBudget _completionBudget = new(TimeSpan.FromMilliseconds(44_500), TimeSpan.FromSeconds(45));
    private static ManagedLifetimeProtocol Protocol { get; } = new(TransportFixture.Names, @"Local\CoreFixture.ManagedTree");

    /// <summary>Admission cancellation terminates both Root Bootstrap and a real descendant.</summary>
    [Fact]
    public async Task BootstrapAdmissionCancellationTerminatesOuterJobDescendant()
    {
        RequireWindows();
        TestWorkspace workspace = _workspace;
        string marker = workspace.GetPath("bootstrap-admission-cancel/grandchild.txt");
        ImmutableBootstrapProcessLaunch launch = StartBootstrapTree(
            workspace.RootPath,
            marker,
            "tree-root-wait",
            out AnonymousPipeClientStream client,
            out int rootId);
        await using (client)
        {
            int childId = await ProcessMarkerWaiter.WaitAsync(marker, TestContext.Current.CancellationToken);
            using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
            cancellation.CancelAfter(TimeSpan.FromMilliseconds(100));

            ImmutableBootstrapAdmissionResult result =
                await launch.WaitForAdmissionAsync(_admissionBudget, cancellation.Token);

            Assert.Equal(ImmutableBootstrapAdmissionOutcome.HealthUnavailable, result.Outcome);
            Assert.False(IsRunning(rootId));
            Assert.False(IsRunning(childId));
        }
    }

    /// <summary>An exit before ADMITTED cannot strand a descendant outside cleanup custody.</summary>
    [Fact]
    public async Task BootstrapExitBeforeAdmissionTerminatesOuterJobDescendant()
    {
        RequireWindows();
        TestWorkspace workspace = _workspace;
        string marker = workspace.GetPath("bootstrap-exit-before-admission/grandchild.txt");
        ImmutableBootstrapProcessLaunch launch =
            StartBootstrapTreeWithoutAdmissionWriter(
            workspace.RootPath,
            marker,
            "tree-root-exit",
            out int rootId);
        int childId = await ProcessMarkerWaiter.WaitAsync(marker, TestContext.Current.CancellationToken);

        ImmutableBootstrapAdmissionResult result = await launch.WaitForAdmissionAsync(
            _admissionBudget,
            TestContext.Current.CancellationToken);

        Assert.Equal(ImmutableBootstrapAdmissionOutcome.HealthUnavailable, result.Outcome);
        Assert.False(IsRunning(rootId));
        Assert.False(IsRunning(childId));
    }

    /// <summary>Completion timeout terminates the admitted Root Bootstrap and its descendant.</summary>
    [Fact]
    public async Task BootstrapCompletionTimeoutTerminatesOuterJobDescendant()
    {
        RequireWindows();
        TestWorkspace workspace = _workspace;
        string marker = workspace.GetPath("bootstrap-completion-timeout/grandchild.txt");
        ImmutableBootstrapProcessLaunch launch = StartBootstrapTree(
            workspace.RootPath,
            marker,
            "tree-root-wait",
            out AnonymousPipeClientStream client,
            out int rootId);
        await using (client)
        {
            int childId = await ProcessMarkerWaiter.WaitAsync(marker, TestContext.Current.CancellationToken);
            await client.WriteAsync("ADMITTED\n"u8.ToArray(), TestContext.Current.CancellationToken);
            await client.FlushAsync(TestContext.Current.CancellationToken);
            ImmutableBootstrapAdmissionResult admission = await launch.WaitForAdmissionAsync(
                _admissionBudget,
                TestContext.Current.CancellationToken);
            using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
            cancellation.CancelAfter(TimeSpan.FromMilliseconds(100));

            ImmutableBootstrapCompletionResult completion =
                await launch.WaitForCompletionAsync(_completionBudget, cancellation.Token);

            Assert.Equal(ImmutableBootstrapAdmissionOutcome.Admitted, admission.Outcome);
            Assert.Equal(ImmutableBootstrapCompletionOutcome.Unavailable, completion.Outcome);
            Assert.False(IsRunning(rootId));
            Assert.False(IsRunning(childId));
        }
    }

    /// <summary>Successful exit zero or rollback one releases the accepted outer job tree.</summary>
    [Theory]
    [InlineData("tree-root-exit", ImmutableBootstrapCompletionOutcome.Ready, 0)]
    [InlineData("tree-root-exit", ImmutableBootstrapCompletionOutcome.RolledBack, 1)]
    public async Task BootstrapSuccessReleasesAcceptedOuterJobDescendant(
        string behavior,
        ImmutableBootstrapCompletionOutcome expected,
        int exitCode)
    {
        RequireWindows();
        TestWorkspace workspace = _workspace;
        string marker = workspace.GetPath($"bootstrap-accepted-{exitCode}/grandchild.txt");
        int childId = 0;
        try
        {
            ImmutableBootstrapProcessLaunch launch = StartBootstrapTree(
                workspace.RootPath,
                marker,
                behavior,
                out AnonymousPipeClientStream client,
                out _,
                exitCode);
            await using (client)
            {
                childId = await ProcessMarkerWaiter.WaitAsync(marker, TestContext.Current.CancellationToken);
                await client.WriteAsync("ADMITTED\n"u8.ToArray(), TestContext.Current.CancellationToken);
                await client.FlushAsync(TestContext.Current.CancellationToken);

                ImmutableBootstrapAdmissionResult admission = await launch.WaitForAdmissionAsync(
                    _admissionBudget,
                    TestContext.Current.CancellationToken);
                ImmutableBootstrapCompletionResult completion = await launch.WaitForCompletionAsync(
                    _completionBudget,
                    TestContext.Current.CancellationToken);

                Assert.Equal(ImmutableBootstrapAdmissionOutcome.Admitted, admission.Outcome);
                Assert.Equal(expected, completion.Outcome);
                Assert.Equal(exitCode, completion.ExitCode);
                Assert.True(IsRunning(childId));
            }
        }
        finally
        {
            TerminateProcess(childId);
        }
    }

    /// <summary>A later failed invocation cannot recapture an earlier accepted Desktop tree.</summary>
    [Fact]
    public async Task SequentialBootstrapFailurePreservesPriorAcceptedDescendant()
    {
        RequireWindows();
        TestWorkspace workspace = _workspace;
        int acceptedChildId = 0;
        try
        {
            string acceptedMarker = workspace.GetPath("bootstrap-first-accepted/grandchild.txt");
            ImmutableBootstrapProcessLaunch accepted = StartBootstrapTree(
                workspace.RootPath,
                acceptedMarker,
                "tree-root-exit",
                out AnonymousPipeClientStream acceptedClient,
                out _);
            await using (acceptedClient)
            {
                acceptedChildId = await ProcessMarkerWaiter.WaitAsync(acceptedMarker, TestContext.Current.CancellationToken);
                await acceptedClient.WriteAsync(
                    "ADMITTED\n"u8.ToArray(),
                    TestContext.Current.CancellationToken);
                await acceptedClient.FlushAsync(TestContext.Current.CancellationToken);

                ImmutableBootstrapAdmissionResult admission = await accepted.WaitForAdmissionAsync(
                    _admissionBudget,
                    TestContext.Current.CancellationToken);
                ImmutableBootstrapCompletionResult completion = await accepted.WaitForCompletionAsync(
                    _completionBudget,
                    TestContext.Current.CancellationToken);

                Assert.Equal(ImmutableBootstrapAdmissionOutcome.Admitted, admission.Outcome);
                Assert.Equal(ImmutableBootstrapCompletionOutcome.Ready, completion.Outcome);
                Assert.True(IsRunning(acceptedChildId));
            }
            // The accepted receipt is closed before the later invocation starts.
            accepted.Dispose();

            string failedMarker = workspace.GetPath("bootstrap-second-failed/grandchild.txt");
            ImmutableBootstrapProcessLaunch failed = StartBootstrapTree(
                workspace.RootPath,
                failedMarker,
                "tree-root-wait",
                out AnonymousPipeClientStream failedClient,
                out int failedRootId);
            await using (failedClient)
            {
                int failedChildId = await ProcessMarkerWaiter.WaitAsync(failedMarker, TestContext.Current.CancellationToken);
                using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
                cancellation.CancelAfter(TimeSpan.FromMilliseconds(100));

                ImmutableBootstrapAdmissionResult failedAdmission = await failed.WaitForAdmissionAsync(
                    _admissionBudget,
                    cancellation.Token);

                Assert.Equal(
                    ImmutableBootstrapAdmissionOutcome.HealthUnavailable,
                    failedAdmission.Outcome);
                Assert.False(IsRunning(failedRootId));
                Assert.False(IsRunning(failedChildId));
                Assert.True(IsRunning(acceptedChildId));
            }
        }
        finally
        {
            TerminateProcess(acceptedChildId);
        }
    }

    /// <summary>Admission cancellation kills and confirms the already-started Root Bootstrap.</summary>
    [Fact]
    public async Task BootstrapAdmissionCancellationTerminatesStartedProcess()
    {
        RequireWindows();
        TestWorkspace workspace = _workspace;
        Process process = StartSilentProbe(workspace.RootPath);
        int processId = process.Id;
        using var pipe = new AnonymousPipeServerStream(
            PipeDirection.In,
            HandleInheritability.Inheritable);
        await using var client = new AnonymousPipeClientStream(
            PipeDirection.Out,
            WindowsPipeHandles.DuplicateClient(pipe));
        pipe.DisposeLocalCopyOfClientHandle();
        ImmutableBootstrapProcessLaunch launch =
            CreateBootstrapLaunch(process, pipe, workspace.RootPath);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        using (Process observer = Process.GetProcessById(processId))
        {
            // Open an independent native handle before cleanup can dispose the launch's Process.
            _ = observer.SafeHandle;
            long started = TimeProvider.System.GetTimestamp();
            long cancelledAt = 0;
            await using CancellationTokenRegistration registration = cancellation.Token.Register(() =>
                Interlocked.Exchange(ref cancelledAt, TimeProvider.System.GetTimestamp()));
            cancellation.CancelAfter(TimeSpan.FromMilliseconds(100));

            ImmutableBootstrapAdmissionResult result = await launch.WaitForAdmissionAsync(
                _admissionBudget,
                cancellation.Token);
            TimeSpan returnedAt = TimeProvider.System.GetElapsedTime(started);
            bool exitedAtResult = observer.HasExited;
            TimeSpan sampledAt = TimeProvider.System.GetElapsedTime(started);

            if (result.Outcome != ImmutableBootstrapAdmissionOutcome.HealthUnavailable)
            {
                string diagnostic = await DescribeAdmissionCancellationFailureAsync(
                    observer, result, exitedAtResult, started, Volatile.Read(ref cancelledAt), returnedAt, sampledAt, launch.CleanupCompletion.Status);
                Assert.Fail(diagnostic);
            }
            Assert.Equal(ImmutableBootstrapAdmissionOutcome.HealthUnavailable, result.Outcome);
        }
        AssertProcessExited(processId);
    }

    private static async Task<string> DescribeAdmissionCancellationFailureAsync(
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

    /// <summary>A token cancelled before the wait still aborts and confirms the started tree.</summary>
    [Fact]
    public async Task BootstrapAdmissionPreCancellationStillTerminatesStartedProcess()
    {
        RequireWindows();
        TestWorkspace workspace = _workspace;
        Process process = StartSilentProbe(workspace.RootPath);
        int processId = process.Id;
        using var pipe = new AnonymousPipeServerStream(
            PipeDirection.In,
            HandleInheritability.Inheritable);
        await using var client = new AnonymousPipeClientStream(
            PipeDirection.Out,
            WindowsPipeHandles.DuplicateClient(pipe));
        pipe.DisposeLocalCopyOfClientHandle();
        ImmutableBootstrapProcessLaunch launch =
            CreateBootstrapLaunch(process, pipe, workspace.RootPath);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        await cancellation.CancelAsync();

        ImmutableBootstrapAdmissionResult result = await launch.WaitForAdmissionAsync(
            _admissionBudget,
            cancellation.Token);

        Assert.Equal(ImmutableBootstrapAdmissionOutcome.HealthUnavailable, result.Outcome);
        AssertProcessExited(processId);
    }

    /// <summary>Completion cancellation after ADMITTED still terminates Root Bootstrap.</summary>
    [Fact]
    public async Task BootstrapCompletionCancellationTerminatesAdmittedProcess()
    {
        RequireWindows();
        TestWorkspace workspace = _workspace;
        Process process = StartSilentProbe(workspace.RootPath);
        int processId = process.Id;
        using var pipe = new AnonymousPipeServerStream(
            PipeDirection.In,
            HandleInheritability.Inheritable);
        await using var client = new AnonymousPipeClientStream(
            PipeDirection.Out,
            WindowsPipeHandles.DuplicateClient(pipe));
        pipe.DisposeLocalCopyOfClientHandle();
        ImmutableBootstrapProcessLaunch launch =
            CreateBootstrapLaunch(process, pipe, workspace.RootPath);
        await client.WriteAsync("ADMITTED\n"u8.ToArray(), TestContext.Current.CancellationToken);
        await client.FlushAsync(TestContext.Current.CancellationToken);

        ImmutableBootstrapAdmissionResult admission = await launch.WaitForAdmissionAsync(
            _admissionBudget,
            TestContext.Current.CancellationToken);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.CancelAfter(TimeSpan.FromMilliseconds(100));
        ImmutableBootstrapCompletionResult completion =
            await launch.WaitForCompletionAsync(_completionBudget, cancellation.Token);

        Assert.Equal(ImmutableBootstrapAdmissionOutcome.Admitted, admission.Outcome);
        Assert.Equal(ImmutableBootstrapCompletionOutcome.Unavailable, completion.Outcome);
        AssertProcessExited(processId);
    }

    /// <summary>Admission is one-use and completion cannot run before admission.</summary>
    [Fact]
    public async Task AdmissionAndCompletionHaveExactOneUseOrder()
    {
        RequireWindows();
        TestWorkspace workspace = _workspace;
        Process process = StartSilentProbe(workspace.RootPath);
        int processId = process.Id;
        using var pipe = new AnonymousPipeServerStream(PipeDirection.In, HandleInheritability.None);
        await using var writer = new AnonymousPipeClientStream(PipeDirection.Out, WindowsPipeHandles.DuplicateClient(pipe));
        pipe.DisposeLocalCopyOfClientHandle();
        ImmutableBootstrapProcessLaunch launch = CreateBootstrapLaunch(process, pipe, workspace.RootPath);
        Assert.Equal(ImmutableBootstrapCompletionOutcome.Unavailable,
            (await launch.WaitForCompletionAsync(_completionBudget, TestContext.Current.CancellationToken)).Outcome);
        await writer.WriteAsync("ADMITTED\n"u8.ToArray(), TestContext.Current.CancellationToken);
        await writer.FlushAsync(TestContext.Current.CancellationToken);
        Assert.Equal(ImmutableBootstrapAdmissionOutcome.Admitted,
            (await launch.WaitForAdmissionAsync(_admissionBudget, TestContext.Current.CancellationToken)).Outcome);
        Assert.Equal(ImmutableBootstrapAdmissionOutcome.HealthUnavailable,
            (await launch.WaitForAdmissionAsync(_admissionBudget, TestContext.Current.CancellationToken)).Outcome);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        await cancellation.CancelAsync();
        Assert.Equal(ImmutableBootstrapCompletionOutcome.Unavailable,
            (await launch.WaitForCompletionAsync(_completionBudget, cancellation.Token)).Outcome);
        Assert.False(IsRunning(processId));
    }

    /// <summary>The 32-character ADMITTED bound rejects both adjacent invalid lines and the exact bound.</summary>
    [Theory]
    [InlineData(31)]
    [InlineData(32)]
    [InlineData(33)]
    public async Task AdmissionLineCharacterBoundaryCannotAuthenticateInvalidText(int characters)
    {
        RequireWindows();
        TestWorkspace workspace = _workspace;
        Process process = StartSilentProbe(workspace.RootPath);
        int processId = process.Id;
        using var pipe = new AnonymousPipeServerStream(PipeDirection.In, HandleInheritability.None);
        await using var writer = new AnonymousPipeClientStream(PipeDirection.Out, WindowsPipeHandles.DuplicateClient(pipe));
        pipe.DisposeLocalCopyOfClientHandle();
        ImmutableBootstrapProcessLaunch launch = CreateBootstrapLaunch(process, pipe, workspace.RootPath);
        await writer.WriteAsync(Encoding.UTF8.GetBytes(new string('界', characters) + "\n"), TestContext.Current.CancellationToken);
        await writer.FlushAsync(TestContext.Current.CancellationToken);
        ImmutableBootstrapAdmissionResult result = await launch.WaitForAdmissionAsync(_admissionBudget, TestContext.Current.CancellationToken);
        Assert.Equal(ImmutableBootstrapAdmissionOutcome.HealthUnavailable, result.Outcome);
        Assert.True(result.HasValidShape);
        Assert.False(IsRunning(processId));
    }

    /// <summary>An exact partial line at EOF remains admissible before successful zero or rollback-one completion.</summary>
    [Theory]
    [InlineData(0, ImmutableBootstrapCompletionOutcome.Ready)]
    [InlineData(1, ImmutableBootstrapCompletionOutcome.RolledBack)]
    public async Task ExactAdmissionAtPartialEofAcceptsObservedSuccessfulExit(int code, ImmutableBootstrapCompletionOutcome expected)
    {
        RequireWindows();
        TestWorkspace workspace = _workspace;
        ProcessStartInfo info = ProcessProbe.Create("exit");
        info.Environment["CORE_TEST_PROBE_EXIT_CODE"] = code.ToString(CultureInfo.InvariantCulture);
        Process process = TrackProcess(ProcessLaunchGate.StartContained(info, [], static () => true)
            ?? throw new InvalidOperationException("Exit probe did not start."));
        await process.WaitForExitAsync(TestContext.Current.CancellationToken);
        using var pipe = new AnonymousPipeServerStream(PipeDirection.In, HandleInheritability.None);
        await using var writer = new AnonymousPipeClientStream(PipeDirection.Out, WindowsPipeHandles.DuplicateClient(pipe));
        pipe.DisposeLocalCopyOfClientHandle();
        ImmutableBootstrapProcessLaunch launch = CreateBootstrapLaunch(process, pipe, workspace.RootPath);
        await writer.WriteAsync("ADMITTED"u8.ToArray(), TestContext.Current.CancellationToken);
        await writer.FlushAsync(TestContext.Current.CancellationToken);
        await writer.DisposeAsync();
        Assert.Equal(ImmutableBootstrapAdmissionOutcome.Admitted,
            (await launch.WaitForAdmissionAsync(_admissionBudget, TestContext.Current.CancellationToken)).Outcome);
        ImmutableBootstrapCompletionResult completion = await launch.WaitForCompletionAsync(_completionBudget, TestContext.Current.CancellationToken);
        Assert.Equal(expected, completion.Outcome);
        Assert.Equal(code, completion.ExitCode);
        Assert.True(completion.HasValidShape);
    }

    /// <summary>An admitted Root Bootstrap exit 19 preserves typed termination uncertainty.</summary>
    [Fact]
    public async Task BootstrapAdmissionThenExitNineteenRemainsTerminationUnconfirmed()
    {
        RequireWindows();
        TestWorkspace workspace = _workspace;
        ProcessStartInfo info = ProcessProbe.Create("exit");
        info.Environment["CORE_TEST_PROBE_EXIT_CODE"] = "19";
        Process process = TrackProcess(ProcessLaunchGate.StartContained(info, [], static () => true)
            ?? throw new InvalidOperationException("Exit probe did not start."));
        using var pipe = new AnonymousPipeServerStream(PipeDirection.In, HandleInheritability.Inheritable);
        await using var writer = new AnonymousPipeClientStream(PipeDirection.Out, WindowsPipeHandles.DuplicateClient(pipe));
        pipe.DisposeLocalCopyOfClientHandle();
        ImmutableBootstrapProcessLaunch launch = CreateBootstrapLaunch(process, pipe, workspace.RootPath);
        await writer.WriteAsync("ADMITTED\n"u8.ToArray(), TestContext.Current.CancellationToken);
        await writer.FlushAsync(TestContext.Current.CancellationToken);
        await process.WaitForExitAsync(TestContext.Current.CancellationToken);

        ImmutableBootstrapAdmissionResult admission = await launch.WaitForAdmissionAsync(_admissionBudget, TestContext.Current.CancellationToken);
        ImmutableBootstrapCompletionResult completion = await launch.WaitForCompletionAsync(_completionBudget, TestContext.Current.CancellationToken);

        Assert.Equal(ImmutableBootstrapAdmissionOutcome.Admitted, admission.Outcome);
        Assert.Equal(ImmutableBootstrapCompletionOutcome.TerminationUnconfirmed, completion.Outcome);
        Assert.Equal(19, completion.ExitCode);
    }

    /// <summary>Observed failure codes retain their exact typed reasons when the admission pipe reaches EOF.</summary>
    [Theory]
    [InlineData(18, ImmutableBootstrapExitIssue.StateUnavailable, ImmutableBootstrapAdmissionOutcome.HealthUnavailable)]
    [InlineData(19, ImmutableBootstrapExitIssue.TerminationUnconfirmed, ImmutableBootstrapAdmissionOutcome.TerminationUnconfirmed)]
    [InlineData(22, ImmutableBootstrapExitIssue.InvalidInheritedContext, ImmutableBootstrapAdmissionOutcome.HealthUnavailable)]
    public async Task ObservedPreAdmissionExitPreservesCodeAndIssue(int code, ImmutableBootstrapExitIssue issue, ImmutableBootstrapAdmissionOutcome outcome)
    {
        RequireWindows();
        TestWorkspace workspace = _workspace;
        ProcessStartInfo info = ProcessProbe.Create("exit");
        info.Environment["CORE_TEST_PROBE_EXIT_CODE"] = code.ToString(CultureInfo.InvariantCulture);
        Process process = TrackProcess(ProcessLaunchGate.StartContained(info, [], static () => true)
            ?? throw new InvalidOperationException("Exit probe did not start."));
        await process.WaitForExitAsync(TestContext.Current.CancellationToken);
        using var pipe = new AnonymousPipeServerStream(PipeDirection.In, HandleInheritability.None);
        pipe.DisposeLocalCopyOfClientHandle();
        ImmutableBootstrapProcessLaunch launch = CreateBootstrapLaunch(process, pipe, workspace.RootPath);
        ImmutableBootstrapAdmissionResult result = await launch.WaitForAdmissionAsync(_admissionBudget, TestContext.Current.CancellationToken);
        Assert.Equal(outcome, result.Outcome);
        Assert.Equal(code, result.ExitCode);
        Assert.Equal(issue, result.ExitIssue);
        Assert.True(result.HasValidShape);
    }

    /// <summary>Unfinished creation cannot reserve a caller-visible wait or become an unobserved late launch.</summary>
    [Fact]
    public async Task UnfinishedCreationReturnsTerminationUnconfirmedAndCleanupOwnsLateReceipt()
    {
        RequireWindows();
        TestWorkspace workspace = _workspace;
        using var pipe = new AnonymousPipeServerStream(PipeDirection.In, HandleInheritability.None);
        var creation = new TaskCompletionSource<Process?>(TaskCreationOptions.RunContinuationsAsynchronously);
        ImmutableBootstrapProcessLaunch launch = CreateBootstrapLaunch(creation.Task, pipe, workspace.RootPath);
        try
        {
            ImmutableBootstrapAdmissionResult result = await launch.WaitForAdmissionAsync(
                new ImmutableBootstrapWaitBudget(TimeSpan.Zero, TimeSpan.Zero), TestContext.Current.CancellationToken);
            Assert.Equal(ImmutableBootstrapAdmissionOutcome.TerminationUnconfirmed, result.Outcome);
            Assert.True(result.HasValidShape);
            Process process = StartSilentProbe(workspace.RootPath);
            using Process observer = Process.GetProcessById(process.Id);
            _ = observer.SafeHandle;
            creation.SetResult(process);
            await SignalWait.WaitAsync(observer.WaitForExitAsync(TestContext.Current.CancellationToken), "late bootstrap process exit",
                cancellationToken: TestContext.Current.CancellationToken);
        }
        finally { creation.TrySetResult(null); }
    }

    private ImmutableBootstrapProcessLaunch CreateBootstrapLaunch(
        Process process, AnonymousPipeServerStream admissionPipe, string root,
        IManagedProcessTermination? termination = null) =>
        CreateBootstrapLaunch(Task.FromResult<Process?>(process), admissionPipe, root, termination);

    private ImmutableBootstrapProcessLaunch CreateBootstrapLaunch(
        Task<Process?> startTask, AnonymousPipeServerStream admissionPipe, string root,
        IManagedProcessTermination? termination = null)
    {
        ManagedProcessLifetimeLease lifetime = Acquire(Path.Combine(root, "state.json"));
        BootstrapStartAuthorization? gate = null;
        try
        {
            gate = new BootstrapStartAuthorization(TransportFixture.Names);
            var launch = new ImmutableBootstrapProcessLaunch(startTask, admissionPipe, gate, lifetime,
                termination ?? ManagedProcessTermination.Instance, TimeSpan.FromMilliseconds(500));
            _ = TrackLaunch(launch);
            return launch;
        }
        catch
        {
            gate?.Dispose();
            lifetime.Dispose();
            throw;
        }
    }

    /// <summary>A failed receipt constructor cannot leave the helper's lease locked.</summary>
    [Fact]
    public void FailedLaunchConstructionReleasesLease()
    {
        RequireWindows();
        using var pipe = new AnonymousPipeServerStream(PipeDirection.In, HandleInheritability.None);
        _ = Assert.Throws<ArgumentNullException>(() =>
            CreateBootstrapLaunch((Task<Process?>)null!, pipe, _workspace.RootPath));
        using ManagedProcessLifetimeLease lease = Acquire(_workspace.GetPath("state.json"));
        Assert.Equal(ManagedProcessLifetimeStatus.Active,
            ManagedProcessLifetimeLease.GetStatus(Protocol, _workspace.GetPath("state.json"), ManagedProcessLifetimeKind.Bootstrap));
    }

    /// <summary>A held cleanup returns typed admission uncertainty while retaining the lease.</summary>
    [Fact]
    public async Task BootstrapAdmissionSlowCleanupReturnsTypedUncertaintyWithinTotalDeadline()
    {
        RequireWindows();
        TestWorkspace workspace = _workspace;
        Process process = StartSilentProbe(workspace.RootPath);
        int processId = process.Id;
        using var pipe = new AnonymousPipeServerStream(PipeDirection.In, HandleInheritability.None);
        var termination = new ControlledTermination();
        ImmutableBootstrapProcessLaunch launch = CreateBootstrapLaunch(process, pipe, workspace.RootPath, termination);
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        try
        {
            ImmutableBootstrapAdmissionResult result = await launch.WaitForAdmissionAsync(_admissionBudget, cancellation.Token);
            await termination.Entered.WaitAsync(TestContext.Current.CancellationToken);
            Assert.Equal(ImmutableBootstrapAdmissionOutcome.TerminationUnconfirmed, result.Outcome);
            Assert.Equal(ImmutableBootstrapExitIssue.TerminationUnconfirmed, result.ExitIssue);
            Assert.True(result.HasValidShape);
            await AssertHeldCleanupFinishesAfterReleaseAsync(launch, termination, processId);
        }
        finally { termination.Release.Set(); }
    }

    /// <summary>A held cleanup returns typed completion uncertainty while retaining the lease.</summary>
    [Fact]
    public async Task BootstrapCompletionSlowCleanupReturnsTypedUncertaintyWithinCleanupBudget()
    {
        RequireWindows();
        TestWorkspace workspace = _workspace;
        Process process = StartSilentProbe(workspace.RootPath);
        int processId = process.Id;
        using var pipe = new AnonymousPipeServerStream(PipeDirection.In, HandleInheritability.None);
        await using var client = new AnonymousPipeClientStream(PipeDirection.Out, WindowsPipeHandles.DuplicateClient(pipe));
        pipe.DisposeLocalCopyOfClientHandle();
        var termination = new ControlledTermination();
        ImmutableBootstrapProcessLaunch launch = CreateBootstrapLaunch(process, pipe, workspace.RootPath, termination);
        try
        {
            await client.WriteAsync("ADMITTED\n"u8.ToArray(), TestContext.Current.CancellationToken);
            await client.FlushAsync(TestContext.Current.CancellationToken);
            ImmutableBootstrapAdmissionResult admission = await launch.WaitForAdmissionAsync(_admissionBudget, TestContext.Current.CancellationToken);
            using var cancellation = new CancellationTokenSource();
            await cancellation.CancelAsync();
            ImmutableBootstrapCompletionResult result = await launch.WaitForCompletionAsync(_completionBudget, cancellation.Token);
            await termination.Entered.WaitAsync(TestContext.Current.CancellationToken);
            Assert.Equal(ImmutableBootstrapAdmissionOutcome.Admitted, admission.Outcome);
            Assert.Equal(ImmutableBootstrapCompletionOutcome.TerminationUnconfirmed, result.Outcome);
            Assert.Equal(ImmutableBootstrapExitIssue.TerminationUnconfirmed, result.ExitIssue);
            Assert.True(result.HasValidShape);
            await AssertHeldCleanupFinishesAfterReleaseAsync(launch, termination, processId);
        }
        finally { termination.Release.Set(); }
    }

    private async Task AssertHeldCleanupFinishesAfterReleaseAsync(
        ImmutableBootstrapProcessLaunch launch, ControlledTermination termination, int processId)
    {
        string state = _workspace.GetPath("state.json");
        Assert.False(launch.CleanupCompletion.IsCompleted);
        Assert.Equal(ManagedProcessLifetimeStatus.Active,
            ManagedProcessLifetimeLease.GetStatus(Protocol, state, ManagedProcessLifetimeKind.Bootstrap));
        termination.Release.Set();
        await SignalWait.WaitAsync(launch.CleanupCompletion, "released bootstrap cleanup",
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.False(IsRunning(processId));
        Assert.Equal(ManagedProcessLifetimeStatus.Exited,
            ManagedProcessLifetimeLease.GetStatus(Protocol, state, ManagedProcessLifetimeKind.Bootstrap));
    }

    /// <summary>Workspace deletion waits for actual lease release, even after an early body failure.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task WorkspaceDeletionWaitsForBackgroundCleanup(bool failBody)
    {
        RequireWindows();
        Process process = StartSilentProbe(_workspace.RootPath);
        using var pipe = new AnonymousPipeServerStream(PipeDirection.In, HandleInheritability.None);
        var termination = new ControlledTermination();
        ImmutableBootstrapProcessLaunch launch = CreateBootstrapLaunch(process, pipe, _workspace.RootPath, termination);
        var original = new IOException("Injected early write failure.");
        Task<Exception?> outcome = Record.ExceptionAsync(async () =>
        {
            try { await (failBody ? Task.FromException(original) : Task.CompletedTask); }
            finally { await DisposeAsync(); }
        }).AsTask();
        try
        {
            await termination.Entered.WaitAsync(TestContext.Current.CancellationToken);
            Assert.False(launch.CleanupCompletion.IsCompleted);
            Assert.False(outcome.IsCompleted);
            Assert.True(Directory.Exists(_workspace.RootPath));
            Assert.Equal(ManagedProcessLifetimeStatus.Active,
                ManagedProcessLifetimeLease.GetStatus(Protocol, _workspace.GetPath("state.json"), ManagedProcessLifetimeKind.Bootstrap));
        }
        finally { termination.Release.Set(); }
        await SignalWait.WaitAsync(outcome, "workspace deletion after bootstrap cleanup",
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Same(failBody ? original : null, await outcome);
        Assert.False(Directory.Exists(_workspace.RootPath));
    }

    private sealed class ControlledTermination : IManagedProcessTermination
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

    private ImmutableBootstrapProcessLaunch StartBootstrapTree(
        string root, string marker, string behavior, out AnonymousPipeClientStream client,
        out int processId, int exitCode = 0)
    {
        ImmutableBootstrapProcessLaunch launch = StartBootstrapTreeCore(root, marker, behavior, true,
            out AnonymousPipeClientStream? created, out processId, exitCode);
        client = created ?? throw new InvalidOperationException("Bootstrap admission writer was not created.");
        return TrackLaunch(launch);
    }

    private ImmutableBootstrapProcessLaunch StartBootstrapTreeWithoutAdmissionWriter(
        string root, string marker, string behavior, out int processId) =>
        TrackLaunch(StartBootstrapTreeCore(root, marker, behavior, false, out _, out processId, 0));

    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification =
        "Process, pipe, gate, and lifetime transfer into the returned receipt; the writer transfers to the caller.")]
    private static ImmutableBootstrapProcessLaunch StartBootstrapTreeCore(
        string root, string marker, string behavior, bool provideWriter,
        out AnonymousPipeClientStream? client, out int processId, int exitCode)
    {
        _ = Directory.CreateDirectory(Path.GetDirectoryName(marker)!);
        ManagedProcessLifetimeLease lifetime = Acquire(Path.Combine(root, "bootstrap-state.json"));
        var pipe = new AnonymousPipeServerStream(PipeDirection.In, HandleInheritability.None);
        var gate = new BootstrapStartAuthorization(TransportFixture.Names);
        client = null;
        try
        {
            if (provideWriter)
            {
                client = new AnonymousPipeClientStream(PipeDirection.Out, WindowsPipeHandles.DuplicateClient(pipe));
            }
            pipe.DisposeLocalCopyOfClientHandle();
            ProcessStartInfo info = ProcessProbe.Create(behavior);
            info.Environment["CORE_TEST_PROBE_TREE_MARKER"] = marker;
            info.Environment["CORE_TEST_PROBE_EXIT_CODE"] = exitCode.ToString(CultureInfo.InvariantCulture);
            // This BCL fixture proves parent receipt and Job behavior; linked capture tests
            // separately exercise Core capture and disposal inside the child.
            info.Environment[TransportFixture.Names.LifetimeJob] = lifetime.JobName;
            Process process = ProcessLaunchGate.StartContained(info, [],
                static () => true) ?? throw new InvalidOperationException("Bootstrap tree probe did not start.");
            processId = process.Id;
            return new(Task.FromResult<Process?>(process), pipe, gate, lifetime,
                ManagedProcessTermination.Instance, TimeSpan.FromMilliseconds(500));
        }
        catch
        {
            client?.Dispose();
            pipe.Dispose();
            gate.Dispose();
            lifetime.Dispose();
            throw;
        }
    }

    private static ManagedProcessLifetimeLease Acquire(string state) =>
        ManagedProcessLifetimeLease.TryAcquire(Protocol, state, ManagedProcessLifetimeKind.Bootstrap)
        ?? throw new InvalidOperationException("Bootstrap lifetime was not acquired.");

    private Process StartSilentProbe(string root)
    {
        ProcessStartInfo info = ProcessProbe.Create("silent-wait");
        info.Environment["CORE_TEST_PROBE_MARKER"] = Path.Combine(root, "silent-probe");
        return TrackProcess(ProcessLaunchGate.StartContained(info, [], static () => true)
            ?? throw new InvalidOperationException("Silent probe did not start."));
    }

    private static bool IsRunning(int id)
    {
        if (id == 0) { return false; }
        try { using Process process = Process.GetProcessById(id); return !process.HasExited; }
        catch (ArgumentException) { return false; }
    }

    private static void TerminateProcess(int id)
    {
        if (id == 0) { return; }
        try
        {
            using Process process = Process.GetProcessById(id);
            if (!process.HasExited) { process.Kill(entireProcessTree: true); _ = process.WaitForExit(5_000); }
        }
        catch (Exception exception) when (exception is ArgumentException or Win32Exception) { }
    }

    private static void AssertProcessExited(int id) =>
        _ = Assert.Throws<ArgumentException>(() => Process.GetProcessById(id));
    private static void RequireWindows()
    {
        if (!OperatingSystem.IsWindows()) { Assert.Skip("This test requires Windows contained creation and named Job descendant supervision."); }
    }
}
