// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.MessageCenter;
using Xunit;

namespace Nvt.Core.Tests.MessageCenter;

/// <summary>Characterizes picker acceptance, generation-only completion, and callback fault scope without I/O.</summary>
public sealed partial class ExportWorkflowTests
{
    private static readonly TimeSpan _gateTimeout = TimeSpan.FromSeconds(10);
    private static readonly string[] _failedStatus = ["failed"];

    /// <summary>The frozen ten-second gated write completes after close/reopen without publishing stale status.</summary>
    [Fact]
    public async Task DiagnosticsExportCompletionRejectsReopenedContext()
    {
        var host = new ExportHost();
        var write = new WriteGate();
        host.Export = write.ExportAsync;
        Task exporting = host.Workflow.ExportAsync("diagnostics.json", TestContext.Current.CancellationToken);
        await write.Entered.Task.WaitAsync(_gateTimeout, TestContext.Current.CancellationToken);
        host.Session.Close();
        host.Session.Open();
        write.Release.SetResult();
        await exporting.WaitAsync(_gateTimeout, TestContext.Current.CancellationToken);

        Assert.True(write.Completed);
        host.AssertCall(0, "diagnostics.json", TestContext.Current.CancellationToken);
        Assert.Single(host.Calls);
        Assert.Equal(string.Empty, host.Status);
        host.AssertTrace("export:entered|export:completed");
    }

    /// <summary>Direct export does not validate or normalize destinations, leaving even null and blank handling to the host.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("\0")]
    public async Task DirectExportPassesEdgeDestinationsUnchanged(string? path)
    {
        var host = new ExportHost();

        await host.Workflow.ExportAsync(path!, TestContext.Current.CancellationToken);

        Assert.Single(host.Calls);
        host.AssertCall(0, path, TestContext.Current.CancellationToken);
        Assert.Equal("succeeded", host.Status);
        host.AssertTrace("export:entered|export:completed|succeeded");
    }

    /// <summary>Direct completion checks generation alone in every visibility and pane state, for success and failure.</summary>
    [Theory]
    [InlineData(false, false, false)]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    [InlineData(true, true, false)]
    [InlineData(false, false, true)]
    [InlineData(false, true, true)]
    [InlineData(true, false, true)]
    [InlineData(true, true, true)]
    public async Task DirectCompletionRequiresOnlyUnchangedGeneration(bool isOpen, bool activitySelected, bool fails)
    {
        var host = new ExportHost(isOpen);
        host.Session.SelectActivity(activitySelected);
        long generation = host.Session.ExportContextGeneration;
        var write = new WriteGate { Failure = fails ? new IOException("write failed") : null };
        host.Export = write.ExportAsync;
        Task exporting = host.Workflow.ExportAsync("direct.json", TestContext.Current.CancellationToken);
        await write.Entered.Task.WaitAsync(_gateTimeout, TestContext.Current.CancellationToken);
        Assert.Equal(string.Empty, host.Status);
        write.Release.SetResult();
        await exporting.WaitAsync(_gateTimeout, TestContext.Current.CancellationToken);

        Assert.Equal(generation, host.Session.ExportContextGeneration);
        Assert.Equal(isOpen, host.Session.IsOpen);
        Assert.Equal(activitySelected, host.Session.IsActivitySelected);
        Assert.Single(host.Calls);
        host.AssertCall(0, "direct.json", TestContext.Current.CancellationToken);
        Assert.Equal(fails ? "failed" : "succeeded", host.Status);
        host.AssertTrace(fails ? "export:entered|export:fault|failed" : "export:entered|export:completed|succeeded");
    }

    /// <summary>All expected direct exceptions and their derived types publish failure for both synchronous and task faults.</summary>
    [Theory]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(3, false)]
    [InlineData(4, false)]
    [InlineData(5, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(2, true)]
    [InlineData(3, true)]
    [InlineData(4, true)]
    [InlineData(5, true)]
    public async Task ExpectedDirectFaultPublishesFailure(int kind, bool synchronous)
    {
        var host = new ExportHost();
        Exception failure = ExpectedFailure(kind);
        host.Export = _ => synchronous ? throw failure : Task.FromException(failure);

        await host.Workflow.ExportAsync("failed.json", TestContext.Current.CancellationToken);

        Assert.Single(host.Calls);
        host.AssertCall(0, "failed.json", TestContext.Current.CancellationToken);
        Assert.Equal("failed", host.Status);
        host.AssertTrace("export:entered|export:fault|failed");
    }

    /// <summary>Stale write success and each expected write failure suppress status after every context-changing operation.</summary>
    [Theory]
    [InlineData(0, -1)]
    [InlineData(1, -1)]
    [InlineData(2, -1)]
    [InlineData(3, -1)]
    [InlineData(4, -1)]
    [InlineData(0, 0)]
    [InlineData(1, 0)]
    [InlineData(2, 0)]
    [InlineData(3, 0)]
    [InlineData(4, 0)]
    [InlineData(1, 1)]
    [InlineData(1, 2)]
    public async Task ChangedWriteContextSuppressesSuccessAndExpectedFailure(int change, int faultKind)
    {
        var host = new ExportHost { Status = "newer status" };
        var write = new WriteGate { Failure = faultKind < 0 ? null : ExpectedFailure(faultKind) };
        host.Export = write.ExportAsync;
        Task exporting = host.Workflow.ExportAsync("stale-write.json", TestContext.Current.CancellationToken);
        await write.Entered.Task.WaitAsync(_gateTimeout, TestContext.Current.CancellationToken);
        ChangeContext(host.Session, change);
        write.Release.SetResult();
        await exporting.WaitAsync(_gateTimeout, TestContext.Current.CancellationToken);

        Assert.Single(host.Calls);
        host.AssertCall(0, "stale-write.json", TestContext.Current.CancellationToken);
        Assert.Equal("newer status", host.Status);
        host.AssertTrace(faultKind < 0 ? "export:entered|export:completed" : "export:entered|export:fault");
    }

    /// <summary>Unexpected export faults, including cancellation and wrapped I/O, propagate even when generation is stale.</summary>
    [Theory]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(2, true)]
    public async Task UnexpectedDirectFaultPropagatesUnchanged(int kind, bool stale)
    {
        Exception failure = kind switch
        {
            0 => new InvalidOperationException("unexpected export fault"),
            1 => new AggregateException(new IOException("wrapped write fault")),
            _ => new OperationCanceledException("write canceled", TestContext.Current.CancellationToken),
        };
        var host = new ExportHost { Status = "older status" };
        var write = new WriteGate { Failure = failure };
        host.Export = write.ExportAsync;
        Task exporting = host.Workflow.ExportAsync("unexpected.json", TestContext.Current.CancellationToken);
        await write.Entered.Task.WaitAsync(_gateTimeout, TestContext.Current.CancellationToken);
        if (stale) { host.Session.Close(); host.Session.Open(); }
        write.Release.SetResult();

        Exception? thrown = await Record.ExceptionAsync(() => exporting.WaitAsync(_gateTimeout, TestContext.Current.CancellationToken));

        Assert.Same(failure, thrown);
        Assert.Single(host.Calls);
        host.AssertCall(0, "unexpected.json", TestContext.Current.CancellationToken);
        Assert.Equal("older status", host.Status);
        host.AssertTrace("export:entered|export:fault");
    }

    /// <summary>A pre-canceled direct token is still passed to the exporter; the exporter owns cancellation decisions.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DirectTokenCancellationIsOwnedByExporter(bool exporterCancels)
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        await cancellation.CancelAsync();
        var host = new ExportHost();
        host.Export = token => exporterCancels ? Task.FromCanceled(token) : Task.CompletedTask;

        Exception? thrown = await Record.ExceptionAsync(() => host.Workflow.ExportAsync("canceled.json", cancellation.Token));

        if (exporterCancels)
        {
            OperationCanceledException canceled = Assert.IsAssignableFrom<OperationCanceledException>(thrown);
            Assert.Equal(cancellation.Token, canceled.CancellationToken);
            Assert.Equal(string.Empty, host.Status);
            host.AssertTrace("export:entered|export:fault");
        }
        else
        {
            Assert.Null(thrown);
            Assert.Equal("succeeded", host.Status);
            host.AssertTrace("export:entered|export:completed|succeeded");
        }
        Assert.Single(host.Calls);
        host.AssertCall(0, "canceled.json", cancellation.Token);
    }

    /// <summary>The success callback remains inside the expected-exception catch, so expected faults invoke failure next.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task ExpectedSuccessCallbackFaultInvokesFailure(int kind)
    {
        var host = new ExportHost { Success = () => throw ExpectedFailure(kind) };

        await host.Workflow.ExportAsync("callback.json", TestContext.Current.CancellationToken);

        Assert.Single(host.Calls);
        host.AssertCall(0, "callback.json", TestContext.Current.CancellationToken);
        Assert.Equal("failed", host.Status);
        host.AssertTrace("export:entered|export:completed|succeeded|failed");
    }

    /// <summary>A success callback that changes generation before its expected fault cannot publish a stale failure.</summary>
    [Fact]
    public async Task SuccessCallbackGenerationChangeSuppressesExpectedFailure()
    {
        var host = new ExportHost();
        host.Success = () => { host.Session.Close(); throw new IOException("callback fault"); };

        await host.Workflow.ExportAsync("callback.json", TestContext.Current.CancellationToken);

        Assert.Single(host.Calls);
        host.AssertCall(0, "callback.json", TestContext.Current.CancellationToken);
        Assert.Equal("succeeded", host.Status);
        host.AssertTrace("export:entered|export:completed|succeeded");
    }

    /// <summary>Unexpected success callback faults and cancellation propagate without failure publication.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UnexpectedSuccessCallbackFaultPropagates(bool canceled)
    {
        Exception failure = canceled
            ? new OperationCanceledException("callback canceled", TestContext.Current.CancellationToken)
            : new InvalidOperationException("callback fault");
        var host = new ExportHost { Success = () => throw failure };

        Exception? thrown = await Record.ExceptionAsync(() => host.Workflow.ExportAsync("callback.json", TestContext.Current.CancellationToken));

        Assert.Same(failure, thrown);
        Assert.Single(host.Calls);
        host.AssertCall(0, "callback.json", TestContext.Current.CancellationToken);
        host.AssertTrace("export:entered|export:completed|succeeded");
    }

    /// <summary>Failure callback faults propagate exactly once outside both direct and picker catch bodies.</summary>
    [Theory]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(3, false)]
    [InlineData(4, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(2, true)]
    [InlineData(3, true)]
    [InlineData(4, true)]
    public async Task FailureCallbackFaultPropagatesWithoutRecatching(int kind, bool pickerFails)
    {
        Exception failure = kind switch
        {
            3 => new InvalidOperationException("failure callback fault"),
            4 => new OperationCanceledException("failure callback canceled", TestContext.Current.CancellationToken),
            _ => ExpectedFailure(kind),
        };
        var host = new ExportHost { Failure = () => throw failure };
        host.Export = static _ => Task.FromException(new IOException("write fault"));
        host.Picker = static () => Task.FromException<string?>(new IOException("picker fault"));

        Exception? thrown = await Record.ExceptionAsync(() => pickerFails
            ? host.PickAsync()
            : host.Workflow.ExportAsync("callback.json", TestContext.Current.CancellationToken));

        Assert.Same(failure, thrown);
        if (pickerFails) { Assert.Empty(host.Calls); }
        else { Assert.Single(host.Calls); host.AssertCall(0, "callback.json", TestContext.Current.CancellationToken); }
        host.AssertTrace(pickerFails ? "picker:entered|picker:fault|identity|failed" : "export:entered|export:fault|failed");
    }

    /// <summary>A failure callback fault after an expected success callback fault is propagated without being caught again.</summary>
    [Fact]
    public async Task FailureCallbackAfterSuccessCallbackFaultPropagates()
    {
        var failure = new IOException("failure callback fault");
        var host = new ExportHost
        {
            Success = static () => throw new IOException("success callback fault"),
            Failure = () => throw failure,
        };

        Exception? thrown = await Record.ExceptionAsync(() => host.Workflow.ExportAsync("callback.json", TestContext.Current.CancellationToken));

        Assert.Same(failure, thrown);
        Assert.Single(host.Calls);
        host.AssertCall(0, "callback.json", TestContext.Current.CancellationToken);
        host.AssertTrace("export:entered|export:completed|succeeded|failed");
    }

    /// <summary>Generation is captured before invoking the exporter, not after its synchronous work.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DirectGenerationIsCapturedBeforeDelegateInvocation(bool fails)
    {
        var host = new ExportHost();
        host.Export = _ =>
        {
            host.Session.Close();
            return fails ? Task.FromException(new IOException("write fault")) : Task.CompletedTask;
        };

        await host.Workflow.ExportAsync("capture.json", TestContext.Current.CancellationToken);

        Assert.Single(host.Calls);
        host.AssertCall(0, "capture.json", TestContext.Current.CancellationToken);
        Assert.Equal(string.Empty, host.Status);
        host.AssertTrace(fails ? "export:entered|export:fault" : "export:entered|export:completed");
    }

    /// <summary>Overlapping same-generation writes publish each completion in completion order with complete call logs.</summary>
    [Fact]
    public async Task OverlappingWritesDoNotSupersedeOneAnother()
    {
        var host = new ExportHost();
        var first = new WriteGate { Failure = new IOException("first write fault") };
        var second = new WriteGate();
        int calls = 0;
        host.Export = token => ++calls == 1 ? first.ExportAsync(token) : second.ExportAsync(token);
        Task firstExport = host.Workflow.ExportAsync("first.json", TestContext.Current.CancellationToken);
        Task secondExport = host.Workflow.ExportAsync("second.json", TestContext.Current.CancellationToken);
        await Task.WhenAll(first.Entered.Task, second.Entered.Task).WaitAsync(_gateTimeout, TestContext.Current.CancellationToken);
        second.Release.SetResult();
        await secondExport.WaitAsync(_gateTimeout, TestContext.Current.CancellationToken);
        Assert.Equal("succeeded", host.Status);
        first.Release.SetResult();
        await firstExport.WaitAsync(_gateTimeout, TestContext.Current.CancellationToken);

        Assert.Equal(2, host.Calls.Count);
        host.AssertCall(0, "first.json", TestContext.Current.CancellationToken);
        host.AssertCall(1, "second.json", TestContext.Current.CancellationToken);
        Assert.Equal("failed", host.Status);
        host.AssertTrace("export:entered|export:entered|export:completed|succeeded|export:fault|failed");
    }

    /// <summary>The workflow consumes zero, signed extremes, and the session's fixed maximum without incrementing generation.</summary>
    [Theory]
    [InlineData(long.MinValue)]
    [InlineData(-1L)]
    [InlineData(0L)]
    [InlineData(long.MaxValue - 1)]
    [InlineData(long.MaxValue)]
    public async Task DirectExportDoesNotAdvanceGenerationAtBoundaries(long generation)
    {
        var host = new ExportHost(new MessageCenterSession(generation));

        await host.Workflow.ExportAsync("boundary.json", TestContext.Current.CancellationToken);

        Assert.Equal(generation, host.Session.ExportContextGeneration);
        Assert.Single(host.Calls);
        host.AssertCall(0, "boundary.json", TestContext.Current.CancellationToken);
        host.AssertTrace("export:entered|export:completed|succeeded");
    }

    /// <summary>Required constructor inputs are checked in signature order.</summary>
    [Theory]
    [InlineData(0, "session")]
    [InlineData(1, "export")]
    [InlineData(2, "succeeded")]
    [InlineData(3, "failed")]
    public void ConstructorRejectsNullInputsInOrder(int firstNull, string parameter)
    {
        ArgumentNullException thrown = Assert.Throws<ArgumentNullException>(() => new MessageCenterExportWorkflow(
            firstNull == 0 ? null! : new MessageCenterSession(),
            firstNull <= 1 ? null! : static (_, _) => Task.CompletedTask,
            firstNull <= 2 ? null! : static () => { },
            null!));

        Assert.Equal(parameter, thrown.ParamName);
    }

    /// <summary>An exporter delegate that throws before returning a task stays inside the expected-failure scope.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public async Task DirectlyThrowingExporterPublishesExpectedFailure(int kind)
    {
        var session = new MessageCenterSession();
        session.Open();
        var status = new List<string>();
        var workflow = new MessageCenterExportWorkflow(
            session,
            (_, _) => throw ExpectedFailure(kind),
            () => status.Add("succeeded"),
            () => status.Add("failed"));

        await workflow.ExportAsync("failed.json", TestContext.Current.CancellationToken);

        Assert.Equal(_failedStatus, status);
    }

    /// <summary>A directly thrown unexpected fault or cancellation from the exporter propagates without status.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DirectlyThrowingExporterPropagatesUnexpectedFaultAndCancellation(bool cancellation)
    {
        var session = new MessageCenterSession();
        session.Open();
        var status = new List<string>();
        Exception failure = cancellation ? new OperationCanceledException("synthetic cancellation") : new InvalidOperationException("synthetic fault");
        var workflow = new MessageCenterExportWorkflow(
            session,
            (_, _) => throw failure,
            () => status.Add("succeeded"),
            () => status.Add("failed"));

        Exception thrown = await Assert.ThrowsAnyAsync<Exception>(
            () => workflow.ExportAsync("failed.json", TestContext.Current.CancellationToken));

        Assert.Same(failure, thrown);
        Assert.Empty(status);
    }

    private static Exception ExpectedFailure(int kind) => kind switch
    {
        0 => new IOException("synthetic I/O failure"),
        1 => new UnauthorizedAccessException("synthetic access failure"),
        2 => new ArgumentException("synthetic argument failure", nameof(kind)),
        3 => new DirectoryNotFoundException("synthetic directory failure"),
        4 => new ArgumentNullException(nameof(kind)),
        5 => new ArgumentOutOfRangeException(nameof(kind)),
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    private static void ChangeContext(MessageCenterSession session, int change)
    {
        switch (change)
        {
            case 0: session.Close(); break;
            case 1: session.Close(); session.Open(); break;
            case 2: session.SelectActivity(false); break;
            case 3: session.SelectActivity(false); session.SelectActivity(true); break;
            case 4: session.Open(); break;
            default: throw new ArgumentOutOfRangeException(nameof(change));
        }
    }

    private sealed record ExportCall(string? DestinationPath, CancellationToken CancellationToken);

    private sealed class ExportHost
    {
        private readonly object _capturedView = new();

        internal ExportHost(bool isOpen = true) : this(new MessageCenterSession())
        {
            if (isOpen) { Session.Open(); }
        }

        internal ExportHost(MessageCenterSession session)
        {
            Session = session;
            CurrentView = _capturedView;
            Identity = () => ReferenceEquals(CurrentView, _capturedView);
            Workflow = new MessageCenterExportWorkflow(session, ExportAsync, Succeed, Fail);
        }

        internal MessageCenterSession Session { get; }
        internal MessageCenterExportWorkflow Workflow { get; }
        internal List<ExportCall> Calls { get; } = [];
        internal List<string> Trace { get; } = [];
        internal string Status { get; set; } = string.Empty;
        internal object CurrentView { get; set; }
        internal Func<bool> Identity { get; set; }
        internal Func<Task<string?>> Picker { get; set; } = static () => Task.FromResult<string?>("selected.json");
        internal Func<CancellationToken, Task> Export { get; set; } = static _ => Task.CompletedTask;
        internal Action? Success { get; set; }
        internal Action? Failure { get; set; }

        internal Task PickAsync() => Workflow.ExportWithPickerAsync(InvokePickerAsync, IsViewCurrent);

        internal async Task<string?> InvokePickerAsync()
        {
            Trace.Add("picker:entered");
            try
            {
                string? path = await Picker();
                Trace.Add("picker:result");
                return path;
            }
            catch
            {
                Trace.Add("picker:fault");
                throw;
            }
        }

        internal void AssertCall(int index, string? path, CancellationToken cancellationToken)
        {
            Assert.Equal(path, Calls[index].DestinationPath);
            Assert.Equal(cancellationToken, Calls[index].CancellationToken);
        }

        internal void AssertTrace(string expected) => Assert.Equal(expected, string.Join('|', Trace));

        private async Task ExportAsync(string path, CancellationToken cancellationToken)
        {
            Calls.Add(new ExportCall(path, cancellationToken));
            Trace.Add("export:entered");
            try
            {
                await Export(cancellationToken);
                Trace.Add("export:completed");
            }
            catch
            {
                Trace.Add("export:fault");
                throw;
            }
        }

        private bool IsViewCurrent()
        {
            Trace.Add("identity");
            return Identity();
        }

        private void Succeed()
        {
            Trace.Add("succeeded");
            Status = "succeeded";
            Success?.Invoke();
        }

        private void Fail()
        {
            Trace.Add("failed");
            Status = "failed";
            Failure?.Invoke();
        }
    }

    private sealed class WriteGate
    {
        internal TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal bool Completed { get; private set; }
        internal Exception? Failure { get; init; }

        internal async Task ExportAsync(CancellationToken cancellationToken)
        {
            Entered.SetResult();
            await Release.Task.WaitAsync(cancellationToken);
            if (Failure is not null) { throw Failure; }
            Completed = true;
        }
    }
}
