// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Diagnostics;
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
    private readonly BootstrapLaunchTestLifetime _lifetime = new();
    private TestWorkspace Workspace => _lifetime.Workspace;

    /// <summary>Each test owns its workspace and process receipts.</summary>
    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    /// <summary>A failed cleanup retains the workspace and reports its path.</summary>
    public ValueTask DisposeAsync() => _lifetime.DisposeAsync();

    private static readonly ImmutableBootstrapWaitBudget _admissionBudget = new(TimeSpan.FromSeconds(5), TimeSpan.FromMilliseconds(5_500));
    private static readonly ImmutableBootstrapWaitBudget _completionBudget = new(TimeSpan.FromMilliseconds(44_500), TimeSpan.FromSeconds(45));
    private static ManagedLifetimeProtocol Protocol => BootstrapLaunchTestLifetime.Protocol;

    /// <summary>Admission cancellation terminates both Root Bootstrap and a real descendant.</summary>
    [Fact]
    public async Task BootstrapAdmissionCancellationTerminatesOuterJobDescendant()
    {
        RequireWindows();
        TestWorkspace workspace = Workspace;
        string marker = workspace.GetPath("bootstrap-admission-cancel/grandchild.txt");
        ImmutableBootstrapProcessLaunch launch = _lifetime.StartBootstrapTree(
            workspace.RootPath, marker, "tree-root-wait", out AnonymousPipeClientStream client, out int rootId);
        await using (client)
        {
            int childId = await _lifetime.TrackDescendantAsync(marker, TestContext.Current.CancellationToken);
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
        TestWorkspace workspace = Workspace;
        string marker = workspace.GetPath("bootstrap-exit-before-admission/grandchild.txt");
        ImmutableBootstrapProcessLaunch launch = _lifetime.StartBootstrapTreeWithoutAdmissionWriter(
            workspace.RootPath, marker, "tree-root-exit", out int rootId);
        int childId = await _lifetime.TrackDescendantAsync(marker, TestContext.Current.CancellationToken);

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
        TestWorkspace workspace = Workspace;
        string marker = workspace.GetPath("bootstrap-completion-timeout/grandchild.txt");
        ImmutableBootstrapProcessLaunch launch = _lifetime.StartBootstrapTree(
            workspace.RootPath, marker, "tree-root-wait", out AnonymousPipeClientStream client, out int rootId);
        await using (client)
        {
            int childId = await _lifetime.TrackDescendantAsync(marker, TestContext.Current.CancellationToken);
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
        TestWorkspace workspace = Workspace;
        string marker = workspace.GetPath($"bootstrap-accepted-{exitCode}/grandchild.txt");
        int childId = 0;
        try
        {
            ImmutableBootstrapProcessLaunch launch = _lifetime.StartBootstrapTree(
                workspace.RootPath,
                marker,
                behavior,
                out AnonymousPipeClientStream client,
                out _,
                exitCode);
            await using (client)
            {
                childId = await _lifetime.TrackDescendantAsync(marker, TestContext.Current.CancellationToken);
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
            await _lifetime.TerminateProcessAsync(childId);
        }
    }

    /// <summary>A later failed invocation cannot recapture an earlier accepted Desktop tree.</summary>
    [Fact]
    public async Task SequentialBootstrapFailurePreservesPriorAcceptedDescendant()
    {
        RequireWindows();
        TestWorkspace workspace = Workspace;
        int acceptedChildId = 0;
        try
        {
            string acceptedMarker = workspace.GetPath("bootstrap-first-accepted/grandchild.txt");
            ImmutableBootstrapProcessLaunch accepted = _lifetime.StartBootstrapTree(
                workspace.RootPath,
                acceptedMarker,
                "tree-root-exit",
                out AnonymousPipeClientStream acceptedClient,
                out _);
            await using (acceptedClient)
            {
                acceptedChildId = await _lifetime.TrackDescendantAsync(acceptedMarker, TestContext.Current.CancellationToken);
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
            ImmutableBootstrapProcessLaunch failed = _lifetime.StartBootstrapTree(
                workspace.RootPath,
                failedMarker,
                "tree-root-wait",
                out AnonymousPipeClientStream failedClient,
                out int failedRootId);
            await using (failedClient)
            {
                int failedChildId = await _lifetime.TrackDescendantAsync(failedMarker, TestContext.Current.CancellationToken);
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
            await _lifetime.TerminateProcessAsync(acceptedChildId);
        }
    }

    /// <summary>Admission cancellation kills and confirms the already-started Root Bootstrap.</summary>
    [Fact]
    public async Task BootstrapAdmissionCancellationTerminatesStartedProcess()
    {
        RequireWindows();
        TestWorkspace workspace = Workspace;
        Process process = _lifetime.StartSilentProbe(workspace.RootPath);
        int processId = process.Id;
        using var pipe = new AnonymousPipeServerStream(
            PipeDirection.In,
            HandleInheritability.Inheritable);
        await using var client = new AnonymousPipeClientStream(
            PipeDirection.Out,
            WindowsPipeHandles.DuplicateClient(pipe));
        pipe.DisposeLocalCopyOfClientHandle();
        ImmutableBootstrapProcessLaunch launch =
            _lifetime.CreateBootstrapLaunch(process, pipe, workspace.RootPath);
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
                launch.Dispose();
                string diagnostic = await BootstrapLaunchTestLifetime.DescribeAdmissionCancellationFailureAsync(
                    observer, result, exitedAtResult, started, Volatile.Read(ref cancelledAt), returnedAt, sampledAt, launch.CleanupCompletion.Status);
                Assert.Fail(diagnostic);
            }
            Assert.Equal(ImmutableBootstrapAdmissionOutcome.HealthUnavailable, result.Outcome);
        }
        AssertProcessExited(processId);
    }

    /// <summary>A token cancelled before the wait still aborts and confirms the started tree.</summary>
    [Fact]
    public async Task BootstrapAdmissionPreCancellationStillTerminatesStartedProcess()
    {
        RequireWindows();
        TestWorkspace workspace = Workspace;
        Process process = _lifetime.StartSilentProbe(workspace.RootPath);
        int processId = process.Id;
        using var pipe = new AnonymousPipeServerStream(
            PipeDirection.In,
            HandleInheritability.Inheritable);
        await using var client = new AnonymousPipeClientStream(
            PipeDirection.Out,
            WindowsPipeHandles.DuplicateClient(pipe));
        pipe.DisposeLocalCopyOfClientHandle();
        ImmutableBootstrapProcessLaunch launch =
            _lifetime.CreateBootstrapLaunch(process, pipe, workspace.RootPath);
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
        TestWorkspace workspace = Workspace;
        Process process = _lifetime.StartSilentProbe(workspace.RootPath);
        int processId = process.Id;
        using var pipe = new AnonymousPipeServerStream(
            PipeDirection.In,
            HandleInheritability.Inheritable);
        await using var client = new AnonymousPipeClientStream(
            PipeDirection.Out,
            WindowsPipeHandles.DuplicateClient(pipe));
        pipe.DisposeLocalCopyOfClientHandle();
        ImmutableBootstrapProcessLaunch launch =
            _lifetime.CreateBootstrapLaunch(process, pipe, workspace.RootPath);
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
        TestWorkspace workspace = Workspace;
        Process process = _lifetime.StartSilentProbe(workspace.RootPath);
        int processId = process.Id;
        using var pipe = new AnonymousPipeServerStream(PipeDirection.In, HandleInheritability.None);
        await using var writer = new AnonymousPipeClientStream(PipeDirection.Out, WindowsPipeHandles.DuplicateClient(pipe));
        pipe.DisposeLocalCopyOfClientHandle();
        ImmutableBootstrapProcessLaunch launch = _lifetime.CreateBootstrapLaunch(process, pipe, workspace.RootPath);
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
        TestWorkspace workspace = Workspace;
        Process process = _lifetime.StartSilentProbe(workspace.RootPath);
        int processId = process.Id;
        using var pipe = new AnonymousPipeServerStream(PipeDirection.In, HandleInheritability.None);
        await using var writer = new AnonymousPipeClientStream(PipeDirection.Out, WindowsPipeHandles.DuplicateClient(pipe));
        pipe.DisposeLocalCopyOfClientHandle();
        ImmutableBootstrapProcessLaunch launch = _lifetime.CreateBootstrapLaunch(process, pipe, workspace.RootPath);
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
        TestWorkspace workspace = Workspace;
        ProcessStartInfo info = ProcessProbe.Create("exit");
        info.Environment["CORE_TEST_PROBE_EXIT_CODE"] = code.ToString(CultureInfo.InvariantCulture);
        Process process = _lifetime.TrackProcess(ProcessLaunchGate.StartContained(info, [], static () => true)
            ?? throw new InvalidOperationException("Exit probe did not start."));
        await process.WaitForExitAsync(TestContext.Current.CancellationToken);
        using var pipe = new AnonymousPipeServerStream(PipeDirection.In, HandleInheritability.None);
        await using var writer = new AnonymousPipeClientStream(PipeDirection.Out, WindowsPipeHandles.DuplicateClient(pipe));
        pipe.DisposeLocalCopyOfClientHandle();
        ImmutableBootstrapProcessLaunch launch = _lifetime.CreateBootstrapLaunch(process, pipe, workspace.RootPath);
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
        TestWorkspace workspace = Workspace;
        ProcessStartInfo info = ProcessProbe.Create("exit");
        info.Environment["CORE_TEST_PROBE_EXIT_CODE"] = "19";
        Process process = _lifetime.TrackProcess(ProcessLaunchGate.StartContained(info, [], static () => true)
            ?? throw new InvalidOperationException("Exit probe did not start."));
        using var pipe = new AnonymousPipeServerStream(PipeDirection.In, HandleInheritability.Inheritable);
        await using var writer = new AnonymousPipeClientStream(PipeDirection.Out, WindowsPipeHandles.DuplicateClient(pipe));
        pipe.DisposeLocalCopyOfClientHandle();
        ImmutableBootstrapProcessLaunch launch = _lifetime.CreateBootstrapLaunch(process, pipe, workspace.RootPath);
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
        TestWorkspace workspace = Workspace;
        ProcessStartInfo info = ProcessProbe.Create("exit");
        info.Environment["CORE_TEST_PROBE_EXIT_CODE"] = code.ToString(CultureInfo.InvariantCulture);
        Process process = _lifetime.TrackProcess(ProcessLaunchGate.StartContained(info, [], static () => true)
            ?? throw new InvalidOperationException("Exit probe did not start."));
        await process.WaitForExitAsync(TestContext.Current.CancellationToken);
        using var pipe = new AnonymousPipeServerStream(PipeDirection.In, HandleInheritability.None);
        pipe.DisposeLocalCopyOfClientHandle();
        ImmutableBootstrapProcessLaunch launch = _lifetime.CreateBootstrapLaunch(process, pipe, workspace.RootPath);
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
        TestWorkspace workspace = Workspace;
        using var pipe = new AnonymousPipeServerStream(PipeDirection.In, HandleInheritability.None);
        var creation = new TaskCompletionSource<Process?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var termination = new BootstrapLaunchTestLifetime.ControlledTermination();
        ImmutableBootstrapProcessLaunch launch = _lifetime.CreateBootstrapLaunch(creation.Task, pipe, workspace.RootPath, termination);
        try
        {
            ImmutableBootstrapAdmissionResult result = await launch.WaitForAdmissionAsync(
                new ImmutableBootstrapWaitBudget(TimeSpan.Zero, TimeSpan.Zero), TestContext.Current.CancellationToken);
            Assert.Equal(ImmutableBootstrapAdmissionOutcome.TerminationUnconfirmed, result.Outcome);
            Assert.True(result.HasValidShape);
            Assert.False(creation.Task.IsCompleted);
            Process process = _lifetime.StartSilentProbe(workspace.RootPath);
            using Process observer = Process.GetProcessById(process.Id);
            _ = observer.SafeHandle;
            creation.SetResult(process);
            await termination.Entered.WaitAsync(TestContext.Current.CancellationToken);
            Assert.True(termination.Entered.IsSet);
            Assert.False(observer.HasExited);
            Assert.False(termination.Release.IsSet);
            termination.Release.Set();
            launch.Dispose();
            await SignalWait.WaitAsync(launch.CleanupCompletion, "late receipt cleanup",
                cancellationToken: TestContext.Current.CancellationToken);
            await SignalWait.WaitAsync(observer.WaitForExitAsync(TestContext.Current.CancellationToken), "late bootstrap process exit",
                cancellationToken: TestContext.Current.CancellationToken);
        }
        finally
        {
            creation.TrySetResult(null);
            termination.Release.Set();
        }
    }

    /// <summary>A failed receipt constructor cannot leave the helper's lease locked.</summary>
    [Fact]
    public void FailedLaunchConstructionReleasesLease()
    {
        RequireWindows();
        using var pipe = new AnonymousPipeServerStream(PipeDirection.In, HandleInheritability.None);
        _ = Assert.Throws<ArgumentNullException>(() =>
            _lifetime.CreateBootstrapLaunch((Task<Process?>)null!, pipe, Workspace.RootPath));
        using ManagedProcessLifetimeLease lease = BootstrapLaunchTestLifetime.Acquire(Workspace.GetPath("state.json"));
        Assert.Equal(ManagedProcessLifetimeStatus.Active,
            ManagedProcessLifetimeLease.GetStatus(Protocol, Workspace.GetPath("state.json"), ManagedProcessLifetimeKind.Bootstrap));
    }

    /// <summary>A held cleanup returns typed admission uncertainty while retaining the lease.</summary>
    [Fact]
    public async Task BootstrapAdmissionCancellationDuringWaitReturnsUncertaintyBeforeCleanupRelease()
    {
        RequireWindows();
        TestWorkspace workspace = Workspace;
        Process process = _lifetime.StartSilentProbe(workspace.RootPath);
        int processId = process.Id;
        using var pipe = new AnonymousPipeServerStream(PipeDirection.In, HandleInheritability.None);
        await using var client = new AnonymousPipeClientStream(PipeDirection.Out, WindowsPipeHandles.DuplicateClient(pipe));
        pipe.DisposeLocalCopyOfClientHandle();
        var termination = new BootstrapLaunchTestLifetime.ControlledTermination();
        ImmutableBootstrapProcessLaunch launch = _lifetime.CreateBootstrapLaunch(process, pipe, workspace.RootPath, termination);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        try
        {
            Assert.False(cancellation.IsCancellationRequested);
            Task<ImmutableBootstrapAdmissionResult> wait = launch.WaitForAdmissionAsync(_admissionBudget, cancellation.Token).AsTask();
            Assert.False(wait.IsCompleted);
            Assert.False(termination.Entered.IsSet);
            await cancellation.CancelAsync();
            await SignalWait.WaitAsync(wait, "admission cancellation while cleanup is held",
                cancellationToken: TestContext.Current.CancellationToken);
            ImmutableBootstrapAdmissionResult result = await wait;
            await termination.Entered.WaitAsync(TestContext.Current.CancellationToken);
            Assert.Equal(ImmutableBootstrapAdmissionOutcome.TerminationUnconfirmed, result.Outcome);
            Assert.Equal(ImmutableBootstrapExitIssue.TerminationUnconfirmed, result.ExitIssue);
            Assert.True(result.HasValidShape);
            ReleaseHeldCleanup(launch, termination);
            await SignalWait.WaitAsync(launch.CleanupCompletion, "released bootstrap cleanup",
                cancellationToken: TestContext.Current.CancellationToken);
            Assert.False(IsRunning(processId));
            AssertCleanupLifetime(ManagedProcessLifetimeStatus.Exited);
        }
        finally { termination.Release.Set(); }
    }

    /// <summary>A held cleanup returns typed completion uncertainty while retaining the lease.</summary>
    [Fact]
    public async Task BootstrapCompletionCancellationDuringWaitReturnsUncertaintyBeforeCleanupRelease()
    {
        RequireWindows();
        TestWorkspace workspace = Workspace;
        Process process = _lifetime.StartSilentProbe(workspace.RootPath);
        int processId = process.Id;
        using var pipe = new AnonymousPipeServerStream(PipeDirection.In, HandleInheritability.None);
        await using var client = new AnonymousPipeClientStream(PipeDirection.Out, WindowsPipeHandles.DuplicateClient(pipe));
        pipe.DisposeLocalCopyOfClientHandle();
        var termination = new BootstrapLaunchTestLifetime.ControlledTermination();
        ImmutableBootstrapProcessLaunch launch = _lifetime.CreateBootstrapLaunch(process, pipe, workspace.RootPath, termination);
        try
        {
            await client.WriteAsync("ADMITTED\n"u8.ToArray(), TestContext.Current.CancellationToken);
            await client.FlushAsync(TestContext.Current.CancellationToken);
            ImmutableBootstrapAdmissionResult admission = await launch.WaitForAdmissionAsync(_admissionBudget, TestContext.Current.CancellationToken);
            using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
            Assert.False(cancellation.IsCancellationRequested);
            Task<ImmutableBootstrapCompletionResult> wait = launch.WaitForCompletionAsync(_completionBudget, cancellation.Token).AsTask();
            Assert.False(wait.IsCompleted);
            Assert.False(termination.Entered.IsSet);
            await cancellation.CancelAsync();
            await SignalWait.WaitAsync(wait, "completion cancellation while cleanup is held",
                cancellationToken: TestContext.Current.CancellationToken);
            ImmutableBootstrapCompletionResult result = await wait;
            await termination.Entered.WaitAsync(TestContext.Current.CancellationToken);
            Assert.Equal(ImmutableBootstrapAdmissionOutcome.Admitted, admission.Outcome);
            Assert.Equal(ImmutableBootstrapCompletionOutcome.TerminationUnconfirmed, result.Outcome);
            Assert.Equal(ImmutableBootstrapExitIssue.TerminationUnconfirmed, result.ExitIssue);
            Assert.True(result.HasValidShape);
            ReleaseHeldCleanup(launch, termination);
            await SignalWait.WaitAsync(launch.CleanupCompletion, "released bootstrap cleanup",
                cancellationToken: TestContext.Current.CancellationToken);
            Assert.False(IsRunning(processId));
            AssertCleanupLifetime(ManagedProcessLifetimeStatus.Exited);
        }
        finally { termination.Release.Set(); }
    }

    private void ReleaseHeldCleanup(
        ImmutableBootstrapProcessLaunch launch, BootstrapLaunchTestLifetime.ControlledTermination termination)
    {
        launch.Dispose();
        Assert.False(launch.CleanupCompletion.IsCompleted);
        Assert.False(termination.Release.IsSet);
        AssertCleanupLifetime(ManagedProcessLifetimeStatus.Active);
        termination.Release.Set();
    }

    private void AssertCleanupLifetime(ManagedProcessLifetimeStatus expected) => Assert.Equal(expected,
        ManagedProcessLifetimeLease.GetStatus(Protocol, Workspace.GetPath("state.json"), ManagedProcessLifetimeKind.Bootstrap));

    /// <summary>Workspace deletion waits for actual lease release, even after an early body failure.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task WorkspaceDeletionWaitsForBackgroundCleanup(bool failBody)
    {
        RequireWindows();
        await using var lifetime = new BootstrapLaunchTestLifetime(new ExitedBeforeRescueTermination());
        TestWorkspace workspace = lifetime.Workspace;
        Process process = lifetime.StartSilentProbe(workspace.RootPath);
        using var pipe = new AnonymousPipeServerStream(PipeDirection.In, HandleInheritability.None);
        var termination = new BootstrapLaunchTestLifetime.ControlledTermination();
        _ = lifetime.CreateBootstrapLaunch(process, pipe, workspace.RootPath, termination);
        using Process observer = Process.GetProcessById(process.Id);
        _ = observer.SafeHandle;
        var original = new IOException("Injected early write failure.");
        Task<Exception?> outcome = Record.ExceptionAsync(async () =>
        {
            try { await (failBody ? Task.FromException(original) : Task.CompletedTask); }
            finally { await lifetime.DisposeAsync(); }
        }).AsTask();
        try
        {
            await termination.Entered.WaitAsync(TestContext.Current.CancellationToken);
            Assert.False(outcome.IsCompleted);
            Assert.False(observer.HasExited);
            Assert.True(Directory.Exists(workspace.RootPath));
            Assert.Equal(ManagedProcessLifetimeStatus.Active,
                ManagedProcessLifetimeLease.GetStatus(Protocol, workspace.GetPath("state.json"), ManagedProcessLifetimeKind.Bootstrap));
        }
        finally { termination.Release.Set(); }
        await SignalWait.WaitAsync(outcome, "workspace deletion after bootstrap cleanup",
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Same(failBody ? original : null, await outcome);
        Assert.True(observer.HasExited);
        Assert.False(Directory.Exists(workspace.RootPath));
    }

    /// <summary>Cleanup completion alone cannot authorize deletion when the independent observer still sees a live root.</summary>
    [Fact]
    public async Task WorkspaceRetainedWhenCleanupCannotConfirmProcessExit()
    {
        RequireWindows();
        var unconfirmed = new BootstrapLaunchTestLifetime.UnconfirmedTermination();
        var lifetime = new BootstrapLaunchTestLifetime(unconfirmed);
        Process? process = null;
        Process? observer = null;
        ImmutableBootstrapProcessLaunch? launch = null;
        Exception? expectedFailure = null;
        List<Exception> failures = [];
        Exception? bodyFailure = await Record.ExceptionAsync(async () =>
        {
            process = lifetime.StartSilentProbe(lifetime.Workspace.RootPath);
            observer = Process.GetProcessById(process.Id);
            _ = observer.SafeHandle;
            using var pipe = new AnonymousPipeServerStream(PipeDirection.In, HandleInheritability.None);
            launch = lifetime.CreateBootstrapLaunch(process, pipe, lifetime.Workspace.RootPath, unconfirmed);
            launch.Dispose();
            await SignalWait.WaitAsync(launch.CleanupCompletion, "unconfirmed bootstrap cleanup",
                cancellationToken: TestContext.Current.CancellationToken);
            Assert.False(observer.HasExited);

            expectedFailure = await Record.ExceptionAsync(async () => await lifetime.DisposeAsync());

            Assert.NotNull(expectedFailure);
            Assert.Contains(lifetime.Workspace.RootPath, expectedFailure.Message, StringComparison.Ordinal);
            Assert.False(observer.HasExited);
            Assert.True(Directory.Exists(lifetime.Workspace.RootPath));
        });
        if (bodyFailure is not null) { failures.Add(bodyFailure); }
        Exception? rescueFailure = await Record.ExceptionAsync(async () =>
        {
            Process? remaining = launch is null ? process : observer;
            if (remaining is not null)
            {
                // Rescue must finish before handles close, even when the test has been cancelled.
                Task<ManagedProcessTerminationResult> termination = Task.Run(
                    () => ManagedProcessTermination.Instance.ConfirmExited(remaining), CancellationToken.None);
                await SignalWait.WaitAsync(termination, "retained workspace test process exit",
                    cancellationToken: CancellationToken.None);
                Assert.True((await termination).IsExitConfirmed);
            }
        });
        if (rescueFailure is not null) { failures.Add(rescueFailure); }
        // Disposing again returns the first task. Its failure is read below instead of being thrown here.
        Task disposal = lifetime.DisposeAsync().AsTask();
        await disposal.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing | ConfigureAwaitOptions.ContinueOnCapturedContext);
        observer?.Dispose();
        Exception? releaseFailure = await Record.ExceptionAsync(async () =>
        {
            Exception? failure = disposal.Exception?.InnerException;
            if (expectedFailure is not null) { Assert.Same(expectedFailure, failure); }
            else if (failure is not null) { failures.Add(failure); }
            if (launch is null || launch.CleanupCompletion.IsCompleted) { await lifetime.Workspace.DisposeAsync(); }
        });
        if (releaseFailure is not null) { failures.Add(releaseFailure); }
        if (failures.Count != 0)
        {
            throw new AggregateException(failures);
        }
    }

    private sealed class ExitedBeforeRescueTermination : IManagedProcessTermination
    {
        public ManagedProcessTerminationResult ConfirmExited(Process process)
        {
            try { Assert.True(process.HasExited, "Product cleanup must exit before helper rescue."); }
            finally { _ = ManagedProcessTermination.Instance.ConfirmExited(process); }
            return new(true, process.ExitCode);
        }
    }

    private static bool IsRunning(int id)
    {
        if (id == 0) { return false; }
        try { using Process process = Process.GetProcessById(id); return !process.HasExited; }
        catch (ArgumentException) { return false; }
    }

    private static void AssertProcessExited(int id) =>
        _ = Assert.Throws<ArgumentException>(() => Process.GetProcessById(id));
    private static void RequireWindows()
    {
        if (!OperatingSystem.IsWindows()) { Assert.Skip("This test requires Windows contained creation and named Job descendant supervision."); }
    }
}
