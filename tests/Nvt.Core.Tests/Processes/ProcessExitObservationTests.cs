// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using Nvt.Core.Processes;
using Nvt.Core.TestSupport;
using Xunit;

namespace Nvt.Core.Tests.Processes;

/// <summary>
/// The production exit observation against a child whose exit code is readable while Windows has not yet finished
/// tearing it down. A debugger holds the child at its last debug event, so no timing decides the outcome.
/// </summary>
[Collection(ProcessSerialCollection.Name)]
public sealed class ProcessExitObservationTests
{
    /// <summary>The exit is not reported before the process object is signaled, and cancellation still ends the wait.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExitIsNotReportedWhileTheChildIsStillBeingTornDown(bool cancel)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Holding a child in teardown needs the Windows debug API.");
        using var cancellation = new CancellationTokenSource();
        using var child = ChildProcessFixture.Start(ProcessProbe.Executable, ["--mode", "silent-wait"]);
        using Process process = Process.GetProcessById(child.ProcessId);
        // Opened while the child runs, as the runner's handle is. .NET opens no new handle once the exit code is set.
        _ = process.SafeHandle;
        using var teardown = new TeardownHold(process.Id);
        process.Kill();
        teardown.WaitUntilHeld();
        Assert.True(process.HasExited);
        Assert.False(IsSignaled(process));

        Task observed = ExternalProcessRunnerSeams.Production.ObserveExit(process, cancellation.Token);

        Assert.False(observed.IsCompleted);
        if (cancel)
        {
            await cancellation.CancelAsync();
            _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(
                () => observed.WaitAsync(ProcessProbe.FixtureBound, TestContext.Current.CancellationToken));
            return;
        }

        teardown.Release();
        await observed.WaitAsync(ProcessProbe.FixtureBound, TestContext.Current.CancellationToken);
        Assert.True(IsSignaled(process));
    }

    private static bool IsSignaled(Process process)
    {
        using var processObject = new ManualResetEvent(false)
        {
            SafeWaitHandle = new SafeWaitHandle(process.Handle, ownsHandle: false),
        };
        return processObject.WaitOne(TimeSpan.Zero);
    }

    /// <summary>Debugs one child and does not continue its exit event until released.</summary>
    private sealed class TeardownHold : IDisposable
    {
        private const uint CreateProcessEvent = 3;
        private const uint ExceptionEvent = 1;
        private const uint ExitProcessEvent = 5;
        private const uint LoadDllEvent = 6;
        private const uint BreakpointException = 0x80000003;
        private const uint ContinueStatus = 0x00010002;
        private const uint ExceptionNotHandled = 0x80010001;

        private readonly ManualResetEventSlim _attached = new();
        private readonly ManualResetEventSlim _held = new();
        private readonly ManualResetEventSlim _release = new();
        private readonly Task _debugger;

        internal TeardownHold(int processId)
        {
            // Windows delivers debug events only to the thread that attached, so one thread does both.
            _debugger = Task.Factory.StartNew(
                () => RunDebugger(processId),
                CancellationToken.None,
                TaskCreationOptions.LongRunning,
                TaskScheduler.Default);
            WaitFor(_attached);
        }

        internal void WaitUntilHeld() => WaitFor(_held);

        internal void Release() => _release.Set();

        public void Dispose()
        {
            Release();
            _ = ((IAsyncResult)_debugger).AsyncWaitHandle.WaitOne(ProcessProbe.FixtureBound);
            _attached.Dispose();
            _held.Dispose();
            _release.Dispose();
        }

        private void WaitFor(ManualResetEventSlim signal) => Assert.True(
            signal.WaitHandle.WaitOne(ProcessProbe.FixtureBound),
            $"The debugger did not reach the expected point. {_debugger.Exception}");

        private void RunDebugger(int processId)
        {
            Check(DebugActiveProcess(processId));
            _attached.Set();
            while (true)
            {
                Check(WaitForDebugEvent(out DebugEvent debugEvent, (uint)ProcessProbe.FixtureBound.TotalMilliseconds));
                if (debugEvent.Code is CreateProcessEvent or LoadDllEvent)
                {
                    // These two events hand the debugger a file handle that it has to close.
                    new SafeFileHandle(debugEvent.Data.File, ownsHandle: true).Dispose();
                }

                if (debugEvent.Code == ExitProcessEvent)
                {
                    _held.Set();
                    _ = _release.WaitHandle.WaitOne(ProcessProbe.FixtureBound);
                }

                uint status = debugEvent.Code == ExceptionEvent && debugEvent.Data.ExceptionCode != BreakpointException
                    ? ExceptionNotHandled
                    : ContinueStatus;
                Check(ContinueDebugEvent(debugEvent.ProcessId, debugEvent.ThreadId, status));
                if (debugEvent.Code == ExitProcessEvent)
                {
                    return;
                }
            }
        }

        private static void Check(bool succeeded)
        {
            if (!succeeded)
            {
                throw new Win32Exception(Marshal.GetLastPInvokeError());
            }
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool DebugActiveProcess(int processId);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool WaitForDebugEvent(out DebugEvent debugEvent, uint milliseconds);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool ContinueDebugEvent(int processId, int threadId, uint status);

        [StructLayout(LayoutKind.Sequential)]
        private struct DebugEvent
        {
            public uint Code;
            public int ProcessId;
            public int ThreadId;
            public DebugEventData Data;
        }

        /// <summary>The union of DEBUG_EVENT, sized for its largest member; only the fields read here are named.</summary>
        [StructLayout(LayoutKind.Explicit, Size = 160)]
        private struct DebugEventData
        {
            [FieldOffset(0)]
            public IntPtr File;

            [FieldOffset(0)]
            public uint ExceptionCode;
        }
    }
}
