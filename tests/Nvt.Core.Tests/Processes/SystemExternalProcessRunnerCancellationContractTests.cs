// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Processes;
using Nvt.Core.TestSupport;
using Xunit;

namespace Nvt.Core.Tests.Processes;

/// <summary>Caller cancellation failures must not strand process work or its invocation slot.</summary>
[Collection(ProcessSerialCollection.Name)]
public sealed class SystemExternalProcessRunnerCancellationContractTests
{
    [Fact]
    public async Task ThrowingCallerCancellationCallbackStillCancelsRunAndReleasesCapacity()
    {
        using var workspace = TestWorkspace.Create();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var started = new SignalWait("process started");
        var released = new SignalWait("process resources released");
        var runner = new SystemExternalProcessRunner(ExternalProcessRunnerSeams.Production with
        {
            Capacity = new ExternalProcessCapacity(1),
            Observe = phase =>
            {
                if (phase == ExternalProcessRunnerPhase.Started) started.Set();
                if (phase == ExternalProcessRunnerPhase.ResourcesReleased) released.Set();
            },
        });
        string releasePath = workspace.GetPath("release");
        var request = new ExternalProcessStartInfo(ProcessProbe.Executable, workspace.RootPath,
            ["--mode", "silent-wait", "--release-path", releasePath], TimeSpan.FromSeconds(60));
        Task<ExternalProcessResult> run = runner.RunAsync(request, cancellation.Token).AsTask();

        try
        {
            await started.WaitAsync(TestContext.Current.CancellationToken);
            var failure = new InvalidOperationException("Synthetic caller callback failure.");
            using var registration = cancellation.Token.Register(() => throw failure);
            var error = await Assert.ThrowsAsync<AggregateException>(() => cancellation.CancelAsync());
            Assert.Same(failure, Assert.Single(error.InnerExceptions));

            var canceled = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                run.WaitAsync(SignalWait.DefaultWatchdog, TestContext.Current.CancellationToken));
            Assert.Equal(cancellation.Token, canceled.CancellationToken);
            await released.WaitAsync(TestContext.Current.CancellationToken);

            var nextRequest = new ExternalProcessStartInfo(ProcessProbe.Executable, workspace.RootPath,
                ["--mode", "exit", "--exit-code", "7"], TimeSpan.FromSeconds(60));
            var next = await runner.RunAsync(nextRequest, TestContext.Current.CancellationToken);
            Assert.Equal(7, next.ExitCode);
            Assert.Equal(ExternalProcessCleanup.Complete, next.Cleanup);
        }
        finally
        {
            TestFiles.WriteAllBytes(releasePath, []);
            await released.WaitAsync(TestContext.Current.CancellationToken);
        }
    }
}
