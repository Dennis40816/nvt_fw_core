// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Headless.XUnit;
using Nvt.Core.Avalonia.RuntimeQuery;
using Nvt.Core.Avalonia.Threading;
using Nvt.Core.RuntimeQuery;
using Xunit;

namespace Nvt.Core.Avalonia.Tests.RuntimeQuery;

public sealed partial class RuntimeQueryGenericCommandsTests
{
    /// <summary>The frozen command-line parser sends a valueless name as true, which is an unknown page.</summary>
    [AvaloniaFact]
    public async Task PageWithValuelessCommandLineNameReturnsUnknownPage()
    {
        var navigation = new TestNavigation();
        var router = Router(Options(navigation: navigation));
        string[] commandLine = ["query", "page", "--name"];
        var (request, handled, exitCode, output) = await RuntimeQueryTestValues.ReadCommandLineRequestAsync(commandLine, router.RegisteredCommands);

        Assert.True(handled);
        Assert.Equal(0, exitCode);
        Assert.Equal(_emptyCommandLineReply, output);
        Assert.Equal(RuntimeQueryTestValues.Version, request.Version);
        Assert.Equal("page", request.Command);
        Assert.NotNull(request.Args);
        var args = request.Args;
        Assert.Equal(new KeyValuePair<string, string>("name", "true"), Assert.Single(args));
        AssertFailure(await router.RouteAsync(request.Command, args, TestContext.Current.CancellationToken),
            "UNKNOWN_PAGE", "Unknown page 'true'. Valid pages: zeta, alpha.");
        Assert.Equal("zeta", navigation.CurrentPage);
        Assert.Equal(0, navigation.SwitchCalls);
    }

    /// <summary>A posted tool close awaits host stop while the real pipe finishes the exit response.</summary>
    [AvaloniaFact]
    public async Task ExitResponseSurvivesToolCloseStoppingHost()
    {
        var original = RuntimeQueryTestValues.DispatcherField.GetValue(null);
        var pipeName = RuntimeQueryTestValues.NewPipeName();
        var responseProduced = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseResponse = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var closeStarted = new TaskCompletionSource<Task>(TaskCreationOptions.RunContinuationsAsynchronously);
        Task closeFinished = Task.CompletedTask;
        RuntimeQueryHost? host = null;
        async Task CloseAsync()
        {
            Assert.True(UiThread.IsCurrent(out _, out _));
            var stopTask = host!.StopAsync();
            closeStarted.SetResult(stopTask);
            await stopTask;
        }
        var options = Options() with
        {
            Close = () => closeFinished = CloseAsync()
        };
        var router = Router(options);
        var handler = RuntimeQueryUiThread.Wrap(async (request, version, token) =>
        {
            var response = await router.ExecuteAsync(request, version, token);
            responseProduced.SetResult();
            await releaseResponse.Task.WaitAsync(token);
            return response;
        }, RuntimeQueryTestValues.NfhError);
        host = new RuntimeQueryHost(() => RuntimeQueryTestValues.CreateServer(pipeName, handler));
        try
        {
            UiThread.RegisterCurrentDispatcher();
            host.Start();
            var clientTask = Task.Run(() => RuntimeQueryIpcClient.SendRequest(pipeName,
                new RuntimeQueryRequest(RuntimeQueryTestValues.Version, "exit", null), 5000, RuntimeQueryTestValues.NfhError));
            await responseProduced.Task.WaitAsync(RuntimeQueryTestValues.WaitBound, TestContext.Current.CancellationToken);
            var stopTask = await closeStarted.Task.WaitAsync(RuntimeQueryTestValues.WaitBound, TestContext.Current.CancellationToken);
            Assert.False(stopTask.IsCompleted);
            Assert.False(closeFinished.IsCompleted);
            Assert.False(clientTask.IsCompleted);
            releaseResponse.SetResult();
            AssertSuccess(await clientTask.WaitAsync(RuntimeQueryTestValues.WaitBound, TestContext.Current.CancellationToken),
                """{"closing":true}""");
            await closeFinished.WaitAsync(RuntimeQueryTestValues.WaitBound, TestContext.Current.CancellationToken);
            Assert.True(stopTask.IsCompletedSuccessfully);
        }
        finally
        {
            releaseResponse.TrySetResult();
            try
            {
                if (closeStarted.Task.IsCompletedSuccessfully)
                {
                    var stopTask = await closeStarted.Task;
                    await stopTask.WaitAsync(RuntimeQueryTestValues.WaitBound, TestContext.Current.CancellationToken);
                }
                await host.StopAsync().WaitAsync(RuntimeQueryTestValues.WaitBound, TestContext.Current.CancellationToken);
            }
            finally
            {
                RuntimeQueryTestValues.DispatcherField.SetValue(null, original);
            }
        }
    }
}
