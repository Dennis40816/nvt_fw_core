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
public sealed partial class ImmutableBootstrapProcessLaunchTests
{
    private static ManagedLifetimeProtocol Protocol { get; } = new(TransportFixture.Names, @"Local\CoreFixture.ManagedTree");

    /// <summary>Admission cancellation terminates both Root Bootstrap and a real descendant.</summary>
    [Fact]
    public async Task BootstrapAdmissionCancellationTerminatesOuterJobDescendant()
    {
        RequireWindows();
        using var workspace = TestWorkspace.Create();
        string marker = workspace.GetPath("bootstrap-admission-cancel/grandchild.txt");
        await using BootstrapLaunchTestScope launch = StartBootstrapTree(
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
                await launch.WaitForAdmissionAsync(TransportFixture.StartupBudget, cancellation.Token);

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
        using var workspace = TestWorkspace.Create();
        string marker = workspace.GetPath("bootstrap-exit-before-admission/grandchild.txt");
        await using BootstrapLaunchTestScope launch =
            StartBootstrapTreeWithoutAdmissionWriter(
            workspace.RootPath,
            marker,
            "tree-root-exit",
            out int rootId);
        int childId = await ProcessMarkerWaiter.WaitAsync(marker, TestContext.Current.CancellationToken);

        ImmutableBootstrapAdmissionResult result = await launch.WaitForAdmissionAsync(
            TransportFixture.StartupBudget,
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
        using var workspace = TestWorkspace.Create();
        string marker = workspace.GetPath("bootstrap-completion-timeout/grandchild.txt");
        await using BootstrapLaunchTestScope launch = StartBootstrapTree(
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
                TransportFixture.StartupBudget,
                TestContext.Current.CancellationToken);
            using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
            cancellation.CancelAfter(TimeSpan.FromMilliseconds(100));

            ImmutableBootstrapCompletionResult completion =
                await launch.WaitForCompletionAsync(TransportFixture.StartupBudget, cancellation.Token);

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
        using var workspace = TestWorkspace.Create();
        string marker = workspace.GetPath($"bootstrap-accepted-{exitCode}/grandchild.txt");
        int childId = 0;
        try
        {
            await using BootstrapLaunchTestScope launch = StartBootstrapTree(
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
                    TransportFixture.StartupBudget,
                    TestContext.Current.CancellationToken);
                ImmutableBootstrapCompletionResult completion = await launch.WaitForCompletionAsync(
                    TransportFixture.StartupBudget,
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
        using var workspace = TestWorkspace.Create();
        int acceptedChildId = 0;
        try
        {
            string acceptedMarker = workspace.GetPath("bootstrap-first-accepted/grandchild.txt");
            await using (BootstrapLaunchTestScope accepted = StartBootstrapTree(
                       workspace.RootPath,
                       acceptedMarker,
                       "tree-root-exit",
                       out AnonymousPipeClientStream acceptedClient,
                       out _))
            await using (acceptedClient)
            {
                acceptedChildId = await ProcessMarkerWaiter.WaitAsync(acceptedMarker, TestContext.Current.CancellationToken);
                await acceptedClient.WriteAsync(
                    "ADMITTED\n"u8.ToArray(),
                    TestContext.Current.CancellationToken);
                await acceptedClient.FlushAsync(TestContext.Current.CancellationToken);

                ImmutableBootstrapAdmissionResult admission = await accepted.WaitForAdmissionAsync(
                    TransportFixture.StartupBudget,
                    TestContext.Current.CancellationToken);
                ImmutableBootstrapCompletionResult completion = await accepted.WaitForCompletionAsync(
                    TransportFixture.StartupBudget,
                    TestContext.Current.CancellationToken);

                Assert.Equal(ImmutableBootstrapAdmissionOutcome.Admitted, admission.Outcome);
                Assert.Equal(ImmutableBootstrapCompletionOutcome.Ready, completion.Outcome);
                Assert.True(IsRunning(acceptedChildId));
            }

            string failedMarker = workspace.GetPath("bootstrap-second-failed/grandchild.txt");
            await using BootstrapLaunchTestScope failed = StartBootstrapTree(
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
                    TransportFixture.StartupBudget,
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
        using var workspace = TestWorkspace.Create();
        using Process process = StartSilentProbe(workspace.RootPath);
        int processId = process.Id;
        using var pipe = new AnonymousPipeServerStream(
            PipeDirection.In,
            HandleInheritability.Inheritable);
        await using var client = new AnonymousPipeClientStream(
            PipeDirection.Out,
            WindowsPipeHandles.DuplicateClient(pipe));
        pipe.DisposeLocalCopyOfClientHandle();
        await using BootstrapLaunchTestScope launch =
            new(CreateBootstrapLaunch(process, pipe, workspace.RootPath));
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        using (Process observer = Process.GetProcessById(processId))
        {
            // Open an independent native handle before cleanup can dispose the launch's Process.
            _ = observer.SafeHandle;
            cancellation.CancelAfter(TimeSpan.FromMilliseconds(100));
            ImmutableBootstrapAdmissionResult result = await launch.WaitForAdmissionAsync(
                TransportFixture.StartupBudget, cancellation.Token);
            Assert.Equal(ImmutableBootstrapAdmissionOutcome.HealthUnavailable, result.Outcome);
        }
        AssertProcessExited(processId);
    }

    /// <summary>A token cancelled before the wait still aborts and confirms the started tree.</summary>
    [Fact]
    public async Task BootstrapAdmissionPreCancellationStillTerminatesStartedProcess()
    {
        RequireWindows();
        using var workspace = TestWorkspace.Create();
        using Process process = StartSilentProbe(workspace.RootPath);
        int processId = process.Id;
        using var pipe = new AnonymousPipeServerStream(
            PipeDirection.In,
            HandleInheritability.Inheritable);
        await using var client = new AnonymousPipeClientStream(
            PipeDirection.Out,
            WindowsPipeHandles.DuplicateClient(pipe));
        pipe.DisposeLocalCopyOfClientHandle();
        await using BootstrapLaunchTestScope launch =
            new(CreateBootstrapLaunch(process, pipe, workspace.RootPath));
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        await cancellation.CancelAsync();

        ImmutableBootstrapAdmissionResult result = await launch.WaitForAdmissionAsync(
            TransportFixture.StartupBudget,
            cancellation.Token);

        Assert.Equal(ImmutableBootstrapAdmissionOutcome.HealthUnavailable, result.Outcome);
        AssertProcessExited(processId);
    }

    /// <summary>Completion cancellation after ADMITTED still terminates Root Bootstrap.</summary>
    [Fact]
    public async Task BootstrapCompletionCancellationTerminatesAdmittedProcess()
    {
        RequireWindows();
        using var workspace = TestWorkspace.Create();
        using Process process = StartSilentProbe(workspace.RootPath);
        int processId = process.Id;
        using var pipe = new AnonymousPipeServerStream(
            PipeDirection.In,
            HandleInheritability.Inheritable);
        await using var client = new AnonymousPipeClientStream(
            PipeDirection.Out,
            WindowsPipeHandles.DuplicateClient(pipe));
        pipe.DisposeLocalCopyOfClientHandle();
        await using BootstrapLaunchTestScope launch =
            new(CreateBootstrapLaunch(process, pipe, workspace.RootPath));
        await client.WriteAsync("ADMITTED\n"u8.ToArray(), TestContext.Current.CancellationToken);
        await client.FlushAsync(TestContext.Current.CancellationToken);

        ImmutableBootstrapAdmissionResult admission = await launch.WaitForAdmissionAsync(
            TransportFixture.StartupBudget,
            TestContext.Current.CancellationToken);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.CancelAfter(TimeSpan.FromMilliseconds(100));
        ImmutableBootstrapCompletionResult completion =
            await launch.WaitForCompletionAsync(TransportFixture.StartupBudget, cancellation.Token);

        Assert.Equal(ImmutableBootstrapAdmissionOutcome.Admitted, admission.Outcome);
        Assert.Equal(ImmutableBootstrapCompletionOutcome.Unavailable, completion.Outcome);
        AssertProcessExited(processId);
    }

    /// <summary>Admission is one-use and completion cannot run before admission.</summary>
    [Fact]
    public async Task AdmissionAndCompletionHaveExactOneUseOrder()
    {
        RequireWindows();
        using var workspace = TestWorkspace.Create();
        using Process process = StartSilentProbe(workspace.RootPath);
        int processId = process.Id;
        using var pipe = new AnonymousPipeServerStream(PipeDirection.In, HandleInheritability.None);
        await using var writer = new AnonymousPipeClientStream(PipeDirection.Out, WindowsPipeHandles.DuplicateClient(pipe));
        pipe.DisposeLocalCopyOfClientHandle();
        await using BootstrapLaunchTestScope launch = new(CreateBootstrapLaunch(process, pipe, workspace.RootPath));
        Assert.Equal(ImmutableBootstrapCompletionOutcome.Unavailable,
            (await launch.WaitForCompletionAsync(TransportFixture.StartupBudget, TestContext.Current.CancellationToken)).Outcome);
        await writer.WriteAsync("ADMITTED\n"u8.ToArray(), TestContext.Current.CancellationToken);
        await writer.FlushAsync(TestContext.Current.CancellationToken);
        Assert.Equal(ImmutableBootstrapAdmissionOutcome.Admitted,
            (await launch.WaitForAdmissionAsync(TransportFixture.StartupBudget, TestContext.Current.CancellationToken)).Outcome);
        Assert.Equal(ImmutableBootstrapAdmissionOutcome.HealthUnavailable,
            (await launch.WaitForAdmissionAsync(TransportFixture.StartupBudget, TestContext.Current.CancellationToken)).Outcome);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        await cancellation.CancelAsync();
        Assert.Equal(ImmutableBootstrapCompletionOutcome.Unavailable,
            (await launch.WaitForCompletionAsync(TransportFixture.StartupBudget, cancellation.Token)).Outcome);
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
        using var workspace = TestWorkspace.Create();
        using Process process = StartSilentProbe(workspace.RootPath);
        int processId = process.Id;
        using var pipe = new AnonymousPipeServerStream(PipeDirection.In, HandleInheritability.None);
        await using var writer = new AnonymousPipeClientStream(PipeDirection.Out, WindowsPipeHandles.DuplicateClient(pipe));
        pipe.DisposeLocalCopyOfClientHandle();
        await using BootstrapLaunchTestScope launch = new(CreateBootstrapLaunch(process, pipe, workspace.RootPath));
        await writer.WriteAsync(Encoding.UTF8.GetBytes(new string('界', characters) + "\n"), TestContext.Current.CancellationToken);
        await writer.FlushAsync(TestContext.Current.CancellationToken);
        ImmutableBootstrapAdmissionResult result = await launch.WaitForAdmissionAsync(TransportFixture.StartupBudget, TestContext.Current.CancellationToken);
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
        using var workspace = TestWorkspace.Create();
        ProcessStartInfo info = ProcessProbe.Create("exit");
        info.Environment["CORE_TEST_PROBE_EXIT_CODE"] = code.ToString(CultureInfo.InvariantCulture);
        using Process process = ProcessLaunchGate.StartContained(info, [], static () => true)
            ?? throw new InvalidOperationException("Exit probe did not start.");
        await process.WaitForExitAsync(TestContext.Current.CancellationToken);
        using var pipe = new AnonymousPipeServerStream(PipeDirection.In, HandleInheritability.None);
        await using var writer = new AnonymousPipeClientStream(PipeDirection.Out, WindowsPipeHandles.DuplicateClient(pipe));
        pipe.DisposeLocalCopyOfClientHandle();
        await using BootstrapLaunchTestScope launch = new(CreateBootstrapLaunch(process, pipe, workspace.RootPath));
        await writer.WriteAsync("ADMITTED"u8.ToArray(), TestContext.Current.CancellationToken);
        await writer.FlushAsync(TestContext.Current.CancellationToken);
        await writer.DisposeAsync();
        Assert.Equal(ImmutableBootstrapAdmissionOutcome.Admitted,
            (await launch.WaitForAdmissionAsync(TransportFixture.StartupBudget, TestContext.Current.CancellationToken)).Outcome);
        ImmutableBootstrapCompletionResult completion = await launch.WaitForCompletionAsync(TransportFixture.StartupBudget, TestContext.Current.CancellationToken);
        Assert.Equal(expected, completion.Outcome);
        Assert.Equal(code, completion.ExitCode);
        Assert.True(completion.HasValidShape);
    }

    /// <summary>An admitted Root Bootstrap exit 19 preserves typed termination uncertainty.</summary>
    [Fact]
    public async Task BootstrapAdmissionThenExitNineteenRemainsTerminationUnconfirmed()
    {
        RequireWindows();
        using var workspace = TestWorkspace.Create();
        ProcessStartInfo info = ProcessProbe.Create("exit");
        info.Environment["CORE_TEST_PROBE_EXIT_CODE"] = "19";
        using Process process = ProcessLaunchGate.StartContained(info, [], static () => true)
            ?? throw new InvalidOperationException("Exit probe did not start.");
        using var pipe = new AnonymousPipeServerStream(PipeDirection.In, HandleInheritability.Inheritable);
        await using var writer = new AnonymousPipeClientStream(PipeDirection.Out, WindowsPipeHandles.DuplicateClient(pipe));
        pipe.DisposeLocalCopyOfClientHandle();
        await using BootstrapLaunchTestScope launch = new(CreateBootstrapLaunch(process, pipe, workspace.RootPath));
        await writer.WriteAsync("ADMITTED\n"u8.ToArray(), TestContext.Current.CancellationToken);
        await writer.FlushAsync(TestContext.Current.CancellationToken);
        await process.WaitForExitAsync(TestContext.Current.CancellationToken);

        ImmutableBootstrapAdmissionResult admission = await launch.WaitForAdmissionAsync(TransportFixture.StartupBudget, TestContext.Current.CancellationToken);
        ImmutableBootstrapCompletionResult completion = await launch.WaitForCompletionAsync(TransportFixture.StartupBudget, TestContext.Current.CancellationToken);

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
        using var workspace = TestWorkspace.Create();
        ProcessStartInfo info = ProcessProbe.Create("exit");
        info.Environment["CORE_TEST_PROBE_EXIT_CODE"] = code.ToString(CultureInfo.InvariantCulture);
        using Process process = ProcessLaunchGate.StartContained(info, [], static () => true)
            ?? throw new InvalidOperationException("Exit probe did not start.");
        await process.WaitForExitAsync(TestContext.Current.CancellationToken);
        using var pipe = new AnonymousPipeServerStream(PipeDirection.In, HandleInheritability.None);
        pipe.DisposeLocalCopyOfClientHandle();
        await using BootstrapLaunchTestScope launch = new(CreateBootstrapLaunch(process, pipe, workspace.RootPath));
        ImmutableBootstrapAdmissionResult result = await launch.WaitForAdmissionAsync(TransportFixture.StartupBudget, TestContext.Current.CancellationToken);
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
        using var workspace = TestWorkspace.Create();
        using var pipe = new AnonymousPipeServerStream(PipeDirection.In, HandleInheritability.None);
        using var gate = new BootstrapStartAuthorization(TransportFixture.Names);
        using ManagedProcessLifetimeLease lifetime = Acquire(workspace.GetPath("bootstrap-state.json"));
        var creation = new TaskCompletionSource<Process?>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var receipt = new ImmutableBootstrapProcessLaunch(creation.Task, pipe, gate, lifetime,
            ManagedProcessTermination.Instance, TimeSpan.FromMilliseconds(500));
        await using var launch = new BootstrapLaunchTestScope(receipt);
        try
        {
            ImmutableBootstrapAdmissionResult result = await launch.WaitForAdmissionAsync(
                new ImmutableBootstrapWaitBudget(TimeSpan.Zero, TimeSpan.Zero), TestContext.Current.CancellationToken);
            Assert.Equal(ImmutableBootstrapAdmissionOutcome.TerminationUnconfirmed, result.Outcome);
            Assert.True(result.HasValidShape);
            using Process process = StartSilentProbe(workspace.RootPath);
            using Process observer = Process.GetProcessById(process.Id);
            _ = observer.SafeHandle;
            // The probe exits by itself after a while; the exit below must come from cleanup.
            Assert.False(observer.HasExited);
            creation.SetResult(process);
            try
            {
                await SignalWait.WaitAsync(observer.WaitForExitAsync(TestContext.Current.CancellationToken),
                    "late bootstrap process exit", cancellationToken: TestContext.Current.CancellationToken);
            }
            // Cleanup still waits on this process object; finish it before this block disposes the object.
            finally { await launch.DisposeAsync(); }
        }
        finally { creation.TrySetResult(null); }
    }

    private static ImmutableBootstrapProcessLaunch CreateBootstrapLaunch(
        Process process, AnonymousPipeServerStream admissionPipe, string root,
        IManagedProcessTermination? termination = null)
    {
        ManagedProcessLifetimeLease lifetime = Acquire(Path.Combine(root, "state.json"));
        try
        {
            return new(Task.FromResult<Process?>(process), admissionPipe,
                new BootstrapStartAuthorization(TransportFixture.Names), lifetime,
                termination ?? ManagedProcessTermination.Instance, TimeSpan.FromMilliseconds(500));
        }
        catch { lifetime.Dispose(); throw; }
    }

    /// <summary>A blocked cleanup reports uncertainty when the manual observation expires.</summary>
    [Fact]
    public async Task BootstrapAdmissionBlockedCleanupReturnsTypedUncertainty()
    {
        RequireWindows();
        await AssertAdmissionCleanupObservationAsync(expires: true);
    }

    /// <summary>Cleanup that finishes just inside the observation limit is reported as confirmed.</summary>
    [Fact]
    public async Task BootstrapAdmissionCleanupInsideObservationLimitIsConfirmed()
    {
        RequireWindows();
        await AssertAdmissionCleanupObservationAsync(expires: false);
    }

    /// <summary>The cleanup observation cannot outlast what is left of the caller's total budget.</summary>
    [Fact]
    public async Task BootstrapAdmissionCleanupObservationIsBoundedByRemainingTotal()
    {
        RequireWindows();
        using var workspace = TestWorkspace.Create();
        using Process process = StartSilentProbe(workspace.RootPath);
        int processId = process.Id;
        using var pipe = new AnonymousPipeServerStream(PipeDirection.In, HandleInheritability.None);
        var termination = new BlockedTermination();
        var clock = new ManualTimeProvider(DateTimeOffset.UnixEpoch);
        await using BootstrapLaunchTestScope launch = new(CreateBootstrapLaunch(process, pipe, workspace.RootPath, termination), clock);
        using var registration = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        try
        {
            TimeSpan total = ImmutableBootstrapProcessLaunch.MaximumCleanupObservationBudget - TimeSpan.FromMilliseconds(100);
            Task<ImmutableBootstrapAdmissionResult> pending = launch.WaitForAdmissionAsync(
                new ImmutableBootstrapWaitBudget(TimeSpan.Zero, total), TestContext.Current.CancellationToken).AsTask();
            await termination.Entered.WaitAsync(cancellationToken: TestContext.Current.CancellationToken);
            // A busy machine can use up the total first. Then no timer is registered and the result is already there.
            await SignalWait.WaitAsync(Task.WhenAny(pending, clock.WhenPendingAsync(1, SignalWait.DefaultWatchdog, registration.Token)),
                "cleanup observation timer or used-up total budget", cancellationToken: TestContext.Current.CancellationToken);
            clock.Advance(total);
            await SignalWait.WaitAsync(pending, "admission result within the total budget", cancellationToken: TestContext.Current.CancellationToken);
            Assert.Equal(ImmutableBootstrapAdmissionOutcome.TerminationUnconfirmed, (await pending).Outcome);
            await AssertBackgroundCleanupFinishesAsync(launch, termination, processId, Path.Combine(workspace.RootPath, "state.json"));
        }
        finally
        {
            await registration.CancelAsync();
            termination.Release();
            TerminateProcess(processId);
        }
    }

    /// <summary>An early assertion cannot finish unwinding the fixture while cleanup owns its workspace lease.</summary>
    [Fact]
    public async Task EarlyAssertionFailureWaitsForBackgroundCleanupBeforeWorkspaceDisposal()
    {
        RequireWindows();
        using var workspace = TestWorkspace.Create();
        using Process process = StartSilentProbe(workspace.RootPath);
        int processId = process.Id;
        using var pipe = new AnonymousPipeServerStream(PipeDirection.In, HandleInheritability.None);
        var termination = new BlockedTermination();
        await using var launch = new BootstrapLaunchTestScope(CreateBootstrapLaunch(process, pipe, workspace.RootPath, termination));
        Task failure = Assert.ThrowsAsync<InvalidOperationException>(async () =>
        {
            await using (launch) { throw new InvalidOperationException("Injected assertion failure."); }
        });
        try
        {
            await termination.Entered.WaitAsync(cancellationToken: TestContext.Current.CancellationToken);
            Assert.False(failure.IsCompleted);
            using ManagedProcessLifetimeLease? retained = ManagedProcessLifetimeLease.TryAcquire(
                Protocol, Path.Combine(workspace.RootPath, "state.json"), ManagedProcessLifetimeKind.Bootstrap);
            Assert.Null(retained);
        }
        finally
        {
            termination.Release();
            await SignalWait.WaitAsync(failure, "assertion failure after background cleanup", cancellationToken: CancellationToken.None);
        }
        Assert.False(IsRunning(processId));
        using ManagedProcessLifetimeLease released = Acquire(Path.Combine(workspace.RootPath, "state.json"));
    }

    private static async Task AssertAdmissionCleanupObservationAsync(bool expires)
    {
        using var workspace = TestWorkspace.Create();
        using Process process = StartSilentProbe(workspace.RootPath);
        int processId = process.Id;
        using var pipe = new AnonymousPipeServerStream(PipeDirection.In, HandleInheritability.None);
        var termination = new BlockedTermination();
        var clock = new ManualTimeProvider(DateTimeOffset.UnixEpoch);
        await using BootstrapLaunchTestScope launch = new(CreateBootstrapLaunch(process, pipe, workspace.RootPath, termination), clock);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        await cancellation.CancelAsync();
        try
        {
            Task<ImmutableBootstrapAdmissionResult> pending = launch.WaitForAdmissionAsync(
                TransportFixture.StartupBudget, cancellation.Token).AsTask();
            TimeSpan limit = ImmutableBootstrapProcessLaunch.MaximumCleanupObservationBudget;
            await AdvanceCleanupObservationAsync(clock, termination, expires ? limit : limit - TimeSpan.FromTicks(1));
            if (expires)
            {
                await SignalWait.WaitAsync(pending, "expired admission cleanup observation", cancellationToken: TestContext.Current.CancellationToken);
            }
            else
            {
                Assert.False(pending.IsCompleted);
                termination.Release();
                await SignalWait.WaitAsync(pending, "confirmed admission cleanup", cancellationToken: TestContext.Current.CancellationToken);
            }
            ImmutableBootstrapAdmissionResult result = await pending;
            Assert.Equal(expires ? ImmutableBootstrapAdmissionOutcome.TerminationUnconfirmed :
                ImmutableBootstrapAdmissionOutcome.HealthUnavailable, result.Outcome);
            Assert.Equal(expires ? ImmutableBootstrapExitIssue.TerminationUnconfirmed : ImmutableBootstrapExitIssue.None, result.ExitIssue);
            Assert.True(result.HasValidShape);
            await AssertBackgroundCleanupFinishesAsync(launch, termination, processId, Path.Combine(workspace.RootPath, "state.json"));
        }
        finally { termination.Release(); TerminateProcess(processId); }
    }

    private static async Task AssertBackgroundCleanupFinishesAsync(
        BootstrapLaunchTestScope launch, BlockedTermination termination, int processId, string state)
    {
        termination.Release();
        await launch.DisposeAsync();
        Assert.False(IsRunning(processId));
        using ManagedProcessLifetimeLease released = Acquire(state);
    }

    /// <summary>Completion reports uncertainty while cleanup is held beyond its manual observation.</summary>
    [Fact]
    public async Task BootstrapCompletionBlockedCleanupReturnsTypedUncertainty()
    {
        RequireWindows();
        using var workspace = TestWorkspace.Create();
        using Process process = StartSilentProbe(workspace.RootPath);
        int processId = process.Id;
        using var pipe = new AnonymousPipeServerStream(PipeDirection.In, HandleInheritability.None);
        await using var client = new AnonymousPipeClientStream(PipeDirection.Out, WindowsPipeHandles.DuplicateClient(pipe));
        pipe.DisposeLocalCopyOfClientHandle();
        var termination = new BlockedTermination();
        var clock = new ManualTimeProvider(DateTimeOffset.UnixEpoch);
        await using BootstrapLaunchTestScope launch = new(CreateBootstrapLaunch(process, pipe, workspace.RootPath, termination), clock);
        try
        {
            await client.WriteAsync("ADMITTED\n"u8.ToArray(), TestContext.Current.CancellationToken);
            await client.FlushAsync(TestContext.Current.CancellationToken);
            Assert.Equal(ImmutableBootstrapAdmissionOutcome.Admitted,
                (await launch.WaitForAdmissionAsync(TransportFixture.StartupBudget, TestContext.Current.CancellationToken)).Outcome);
            using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
            await cancellation.CancelAsync();
            Task<ImmutableBootstrapCompletionResult> pending = launch.WaitForCompletionAsync(
                TransportFixture.StartupBudget, cancellation.Token).AsTask();
            await AdvanceCleanupObservationAsync(clock, termination, ImmutableBootstrapProcessLaunch.MaximumCleanupObservationBudget);
            await SignalWait.WaitAsync(pending, "expired completion cleanup observation", cancellationToken: TestContext.Current.CancellationToken);
            ImmutableBootstrapCompletionResult result = await pending;
            Assert.Equal(ImmutableBootstrapCompletionOutcome.TerminationUnconfirmed, result.Outcome);
            Assert.Equal(ImmutableBootstrapExitIssue.TerminationUnconfirmed, result.ExitIssue);
            Assert.True(result.HasValidShape);
            await AssertBackgroundCleanupFinishesAsync(launch, termination, processId, Path.Combine(workspace.RootPath, "state.json"));
        }
        finally { termination.Release(); TerminateProcess(processId); }
    }

    private static async Task AdvanceCleanupObservationAsync(ManualTimeProvider clock, BlockedTermination termination, TimeSpan elapsed)
    {
        await termination.Entered.WaitAsync(cancellationToken: TestContext.Current.CancellationToken);
        await SignalWait.WaitAsync(clock.WhenPendingAsync(1, SignalWait.DefaultWatchdog, TestContext.Current.CancellationToken),
            "cleanup observation timer registration", cancellationToken: TestContext.Current.CancellationToken);
        clock.Advance(elapsed);
    }

    private sealed class BlockedTermination : IManagedProcessTermination
    {
        private readonly SignalWait _release = new("bootstrap termination release");
        internal SignalWait Entered { get; } = new("bootstrap termination entered");
        internal void Release() => _ = _release.Set();
        public ManagedProcessTerminationResult ConfirmExited(Process process)
        {
            _ = Entered.Set();
            TaskBlock.UntilComplete(_release.WaitAsync());
            return ManagedProcessTermination.Instance.ConfirmExited(process);
        }
    }

    private static BootstrapLaunchTestScope StartBootstrapTree(
        string root, string marker, string behavior, out AnonymousPipeClientStream client,
        out int processId, int exitCode = 0)
    {
        var launch = new BootstrapLaunchTestScope(StartBootstrapTreeCore(root, marker, behavior, true,
            out AnonymousPipeClientStream? created, out processId, exitCode));
        client = created ?? throw new InvalidOperationException("Bootstrap admission writer was not created.");
        return launch;
    }

    private static BootstrapLaunchTestScope StartBootstrapTreeWithoutAdmissionWriter(
        string root, string marker, string behavior, out int processId) =>
        new(StartBootstrapTreeCore(root, marker, behavior, false, out _, out processId, 0));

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

    private static Process StartSilentProbe(string root)
    {
        ProcessStartInfo info = ProcessProbe.Create("silent-wait");
        info.Environment["CORE_TEST_PROBE_MARKER"] = Path.Combine(root, "silent-probe");
        return ProcessLaunchGate.StartContained(info, [], static () => true)
            ?? throw new InvalidOperationException("Silent probe did not start.");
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
