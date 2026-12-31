// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.IO.Pipes;
using Nvt.Core.Avalonia.RuntimeQuery;
using Nvt.Core.RuntimeQuery;
using Nvt.Core.TestSupport;
using Xunit;

namespace Nvt.Core.Avalonia.Tests.RuntimeQuery;

/// <summary>Ports the frozen host shutdown tests and characterizes restart and concurrent starts.</summary>
[Collection("RuntimeQuery")]
public sealed class RuntimeQueryHostTests
{
    /// <summary>Stopping before any start completes at once and does not call the factory.</summary>
    [Fact]
    public async Task StopAsyncWhenHostNotStartedCompletes()
    {
        var pipeName = RuntimeQueryTestValues.NewPipeName();
        var calls = 0;
        var host = new RuntimeQueryHost(() =>
        {
            calls++;
            return RuntimeQueryTestValues.CreateServer(pipeName);
        });

        var stopTask = host.StopAsync();
        Assert.True(stopTask.IsCompletedSuccessfully);
        await stopTask.WaitAsync(RuntimeQueryTestValues.ShutdownBound, TestContext.Current.CancellationToken);
        Assert.Equal(0, calls);
    }

    /// <summary>Ports the source's 1500 ms shutdown bound after start.</summary>
    [Fact]
    public async Task StopAsyncWhenHostStartedCompletesWithinTimeout()
    {
        var pipeName = RuntimeQueryTestValues.NewPipeName();
        await using var server = RuntimeQueryTestValues.CreateServer(pipeName);
        var host = new RuntimeQueryHost(() => server);
        try
        {
            host.Start();
            await host.StopAsync().WaitAsync(RuntimeQueryTestValues.ShutdownBound, TestContext.Current.CancellationToken);
            Assert.Throws<ObjectDisposedException>(server.Start);
        }
        finally
        {
            await host.StopAsync().WaitAsync(RuntimeQueryTestValues.ShutdownBound, TestContext.Current.CancellationToken);
        }
    }

    /// <summary>Ports the source's 1500 ms shutdown bound with a connected idle client.</summary>
    [Fact]
    public async Task StopAsyncWhenClientConnectedWithoutRequestCompletesWithinTimeout()
    {
        var pipeName = RuntimeQueryTestValues.NewPipeName();
        await using var server = RuntimeQueryTestValues.CreateServer(pipeName);
        var host = new RuntimeQueryHost(() => server);
        await using var client = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
        try
        {
            host.Start();
            await client.ConnectAsync(1500, TestContext.Current.CancellationToken);
            await host.StopAsync().WaitAsync(RuntimeQueryTestValues.ShutdownBound, TestContext.Current.CancellationToken);
            Assert.Throws<ObjectDisposedException>(server.Start);
        }
        finally
        {
            await host.StopAsync().WaitAsync(RuntimeQueryTestValues.ShutdownBound, TestContext.Current.CancellationToken);
        }
    }

    /// <summary>Two starts create and start only one server.</summary>
    [Fact]
    public async Task StartWhenCalledTwiceCreatesOneServer()
    {
        var pipeName = RuntimeQueryTestValues.NewPipeName();
        var calls = 0;
        var starts = 0;
        var host = new RuntimeQueryHost(() =>
        {
            calls++;
            return RuntimeQueryTestValues.CreateServer(pipeName, diagnostic: (kind, _) =>
            {
                if (kind == RuntimeQueryDiagnostic.Started)
                {
                    Interlocked.Increment(ref starts);
                }
            });
        });
        try
        {
            host.Start();
            host.Start();
            Assert.Equal(1, calls);
            Assert.Equal(1, starts);
        }
        finally
        {
            await host.StopAsync().WaitAsync(RuntimeQueryTestValues.ShutdownBound, TestContext.Current.CancellationToken);
        }
    }

    /// <summary>Starting after a completed stop creates a fresh server on the same test pipe.</summary>
    [Fact]
    public async Task StartAfterStopCreatesNewServer()
    {
        var pipeName = RuntimeQueryTestValues.NewPipeName();
        var servers = new List<RuntimeQueryIpcServer>();
        var host = new RuntimeQueryHost(() =>
        {
            var server = RuntimeQueryTestValues.CreateServer(pipeName);
            servers.Add(server);
            return server;
        });
        try
        {
            host.Start();
            await host.StopAsync().WaitAsync(RuntimeQueryTestValues.ShutdownBound, TestContext.Current.CancellationToken);
            host.Start();
            Assert.Equal(2, servers.Count);
            Assert.NotSame(servers[0], servers[1]);
            await using var client = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
            await client.ConnectAsync(1500, TestContext.Current.CancellationToken);
        }
        finally
        {
            await host.StopAsync().WaitAsync(RuntimeQueryTestValues.ShutdownBound, TestContext.Current.CancellationToken);
        }
    }

    /// <summary>A start while the previous server still finishes a request listens once that stop ends.</summary>
    [Fact]
    public async Task StartDuringAnUnfinishedStopServesAfterTheStop()
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        var pipeName = RuntimeQueryTestValues.NewPipeName();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new SignalWait("Release the held request");
        var host = new RuntimeQueryHost(() => RuntimeQueryTestValues.CreateServer(pipeName, async (_, _, handlerToken) =>
        {
            entered.TrySetResult();
            await release.WaitAsync(handlerToken);
            return RuntimeQueryResponseEnvelope.Success(null);
        }));
        try
        {
            host.Start();
            var first = Task.Run(() => Query(pipeName), token);
            await entered.Task.WaitAsync(RuntimeQueryTestValues.ShutdownBound, token);
            Task stop = host.StopAsync();
            host.Start();
            release.Set();
            await stop.WaitAsync(RuntimeQueryTestValues.ShutdownBound, token);
            Assert.True((await first).Ok);

            Assert.True((await Task.Run(() => Query(pipeName), token)).Ok);
        }
        finally
        {
            release.Set();
            await host.StopAsync().WaitAsync(RuntimeQueryTestValues.ShutdownBound, token);
        }

        static RuntimeQueryResponseEnvelope Query(string pipe) => RuntimeQueryIpcClient.SendRequest(
            pipe, new RuntimeQueryRequest("1", "probe", null), 3000, RuntimeQueryTestValues.NfhError);
    }

    /// <summary>Concurrent start calls share one factory invocation.</summary>
    [Fact]
    public async Task StartWhenCalledConcurrentlyCreatesOneServer()
    {
        var pipeName = RuntimeQueryTestValues.NewPipeName();
        var calls = 0;
        var host = new RuntimeQueryHost(() =>
        {
            Interlocked.Increment(ref calls);
            return RuntimeQueryTestValues.CreateServer(pipeName);
        });
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var starts = Enumerable.Range(0, 8).Select(_ => Task.Run(async () =>
        {
            await release.Task.WaitAsync(RuntimeQueryTestValues.WaitBound, TestContext.Current.CancellationToken);
            host.Start();
        })).ToArray();
        try
        {
            release.SetResult();
            await Task.WhenAll(starts).WaitAsync(RuntimeQueryTestValues.WaitBound, TestContext.Current.CancellationToken);
            Assert.Equal(1, calls);
        }
        finally
        {
            await host.StopAsync().WaitAsync(RuntimeQueryTestValues.ShutdownBound, TestContext.Current.CancellationToken);
        }
    }

    /// <summary>A second stop during the first one returns the same task, so no caller continues early.</summary>
    [Fact]
    public async Task StopAsyncWhenCalledTwiceReturnsTheSameStop()
    {
        var pipeName = RuntimeQueryTestValues.NewPipeName();
        var host = new RuntimeQueryHost(() => RuntimeQueryTestValues.CreateServer(pipeName));
        host.Start();
        var first = host.StopAsync();
        var second = host.StopAsync();
        Assert.Same(first, second);
        await first.WaitAsync(RuntimeQueryTestValues.ShutdownBound, TestContext.Current.CancellationToken);
    }
}
