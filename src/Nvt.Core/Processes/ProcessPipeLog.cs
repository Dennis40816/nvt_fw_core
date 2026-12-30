// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Diagnostics;
using System.Text.Json;
using Microsoft.Win32.SafeHandles;
using Nvt.Core.Hosting;

namespace Nvt.Core.Processes;

// The existing invocation owns these value fields; recording before the latch allocates no diagnostic objects.
internal interface IProcessDrainTiming
{
    ref ProcessDrainTiming GetTiming(bool standardError);
}

internal struct ProcessDrainTiming
{
    internal long CreatedAt;
    internal long DelegateBeganAt;
    internal long DelegateEndedAt;
    internal long EofAt;
    internal long CancelledAt;
    internal long CharactersRead;
    private long _readCount;
    private long _firstReadStartedAt;
    private long _firstReadEndedAt;
    private bool _firstReadReturned;
    private long _lastReadStartedAt;
    private long _lastReadEndedAt;
    private bool _lastReadReturned;

    internal void StartRead()
    {
        _lastReadStartedAt = Stopwatch.GetTimestamp();
        _lastReadEndedAt = 0;
        _lastReadReturned = false;
        if (++_readCount == 1)
        {
            _firstReadStartedAt = _lastReadStartedAt;
        }
    }

    internal void EndRead(bool returned)
    {
        _lastReadEndedAt = Stopwatch.GetTimestamp();
        _lastReadReturned = returned;
        if (_readCount == 1)
        {
            _firstReadEndedAt = _lastReadEndedAt;
            _firstReadReturned = returned;
        }
    }

    internal readonly object ToLog(long origin) => new
    {
        // Creation is stamped immediately before StartNew; the delegate may run before StartNew returns.
        createdMs = ProcessPipeLog.Milliseconds(CreatedAt, origin),
        delegateBeganMs = ProcessPipeLog.Milliseconds(DelegateBeganAt, origin),
        delegateEndedMs = ProcessPipeLog.Milliseconds(DelegateEndedAt, origin),
        readCount = _readCount,
        charactersRead = CharactersRead,
        firstReadStartedMs = ProcessPipeLog.Milliseconds(_firstReadStartedAt, origin),
        firstReadEndedMs = ProcessPipeLog.Milliseconds(_firstReadEndedAt, origin),
        firstReadReturned = _readCount == 0 ? (bool?)null : _firstReadReturned,
        lastReadStartedMs = ProcessPipeLog.Milliseconds(_lastReadStartedAt, origin),
        lastReadEndedMs = ProcessPipeLog.Milliseconds(_lastReadEndedAt, origin),
        lastReadReturned = _readCount == 0 ? (bool?)null : _lastReadReturned,
        eofMs = ProcessPipeLog.Milliseconds(EofAt, origin),
        cancelledMs = ProcessPipeLog.Milliseconds(CancelledAt, origin),
    };
}

/// <summary>Best-effort local diagnostics, activated only after output is classified as held.</summary>
internal sealed class ProcessPipeLog(string path, long origin, object latch)
{
    private static readonly Lock AppendGate = new();
    private ProcessDrainTiming _stdout;
    private ProcessDrainTiming _stderr;
    private long _cleanupEndedAt;
    private long _probeBeganAt;
    private long _probeWokeAt;
    private bool _probeFailed;
    private SafeProcessHandle? _handle;
    private bool? _signalledAtLatch;
    private long _handleSignalledAt;
    private int _cleanupEnded;
    private int _probeEnded;
    private int _written;

    internal static ProcessPipeLog? Start(
        Process process, long clockBeforeUtc, long utcTicks, long clockAfterUtc,
        long exitObservedAt, long graceCheckedAt)
    {
        // Capture pool counters before environment lookup, process enumeration, or diagnostic allocation.
        long latchedAt = Stopwatch.GetTimestamp();
        int poolThreads = ThreadPool.ThreadCount;
        long pendingWork = ThreadPool.PendingWorkItemCount;
#pragma warning disable CA1031 // Optional diagnostics must never change the invocation's result or cleanup.
        try
        {
            string? path = HostEnvironment.GetVariable("NVT_PIPE_LOG");
            if (string.IsNullOrEmpty(path))
            {
                return null;
            }

            int? processThreads = null;
            long processThreadsSampledAt = 0;
            try
            {
                using Process host = Process.GetCurrentProcess();
                processThreads = host.Threads.Count;
                processThreadsSampledAt = Stopwatch.GetTimestamp();
            }
            catch (Exception exception) when (exception is InvalidOperationException or System.ComponentModel.Win32Exception)
            {
                // Thread enumeration is only a sample and may be unavailable during process churn.
            }

            // Map OS wall-clock process times onto the same Stopwatch axis as the recorded events.
            long clock = clockBeforeUtc + ((clockAfterUtc - clockBeforeUtc) / 2);
            var utcAnchor = new DateTime(utcTicks, DateTimeKind.Utc);
            long origin = clock;
            bool processStartKnown = false;
            double? directExitMs = null;
            try
            {
                origin = clock + ExternalProcessCleanupTiming.Ticks(process.StartTime.ToUniversalTime() - utcAnchor);
                processStartKnown = true;
                directExitMs = Milliseconds(
                    clock + ExternalProcessCleanupTiming.Ticks(process.ExitTime.ToUniversalTime() - utcAnchor), origin);
            }
            catch (Exception exception) when (exception is InvalidOperationException or System.ComponentModel.Win32Exception)
            {
                // Keep all other measurements if the OS process times cannot be queried.
            }

            var log = new ProcessPipeLog(path, origin, new
            {
                executable = Path.GetFileName(process.StartInfo.FileName),
                processId = process.Id,
                runnerProcessId = Environment.ProcessId,
                processStartKnown,
                wallClockMappingUncertaintyMs =
                    Stopwatch.GetElapsedTime(clockBeforeUtc, clockAfterUtc).TotalMilliseconds / 2,
                directExitMs,
                exitObservedMs = Milliseconds(exitObservedAt, origin),
                graceCheckedMs = Milliseconds(graceCheckedAt, origin),
                latchedMs = Milliseconds(latchedAt, origin),
                threadPoolThreadCount = poolThreads,
                threadPoolPendingWorkItemCount = pendingWork,
                processThreadCount = processThreads,
                processThreadCountSampledMs = Milliseconds(processThreadsSampledAt, origin),
            });

            // Is the process object really signalled, or did the runner only see an early exit code?
            try
            {
                bool added = false;
                process.SafeHandle.DangerousAddRef(ref added);
                log._handle = added ? process.SafeHandle : null;
                log._signalledAtLatch = log.WaitForHandle(0);
            }
            catch (Exception exception) when (exception is InvalidOperationException or ObjectDisposedException)
            {
                log._handle = null;
            }

            try
            {
                new Thread(log.Probe) { IsBackground = true }.Start();
            }
            catch (Exception)
            {
                log._probeFailed = true;
                Volatile.Write(ref log._probeEnded, 1);
            }

            return log;
        }
        catch (Exception)
        {
            return null;
        }
#pragma warning restore CA1031
    }

    internal void Complete(ProcessDrainTiming stdout, ProcessDrainTiming stderr)
    {
        // Called by Finish, after all tracked tasks and resource disposal, never by the return deadline alone.
        _stdout = stdout;
        _stderr = stderr;
        _cleanupEndedAt = Stopwatch.GetTimestamp();
        Volatile.Write(ref _cleanupEnded, 1);
        TryWrite();
    }

    private void Probe()
    {
        _probeBeganAt = Stopwatch.GetTimestamp();
#pragma warning disable CA1031 // A diagnostic thread must not surface an exception to the host.
        try
        {
#pragma warning disable RS0030 // The requested probe measures a real sleep on a dedicated thread after the latch.
            Thread.Sleep(50);
#pragma warning restore RS0030
            _probeWokeAt = Stopwatch.GetTimestamp();
            if (_handle is not null && WaitForHandle(20000))
            {
                _handleSignalledAt = Stopwatch.GetTimestamp();
            }
        }
        catch (Exception)
        {
            _probeFailed = true;
        }
#pragma warning restore CA1031
        finally
        {
            _handle?.DangerousRelease();
            Volatile.Write(ref _probeEnded, 1);
            TryWrite();
        }
    }

    private bool WaitForHandle(int milliseconds)
    {
        using var wait = new ManualResetEvent(false);
        SafeWaitHandle own = wait.SafeWaitHandle;
        wait.SafeWaitHandle = new SafeWaitHandle(_handle!.DangerousGetHandle(), ownsHandle: false);
        own.Dispose();
        return wait.WaitOne(milliseconds);
    }

    private void TryWrite()
    {
        if (Volatile.Read(ref _cleanupEnded) == 0 || Volatile.Read(ref _probeEnded) == 0 ||
            Interlocked.Exchange(ref _written, 1) != 0)
        {
            return;
        }

#pragma warning disable CA1031 // Logging must not block the caller or fault its cleanup path.
        try
        {
            _ = ThreadPool.QueueUserWorkItem(static log => log.Write(), this, preferLocal: false);
        }
        catch (Exception)
        {
            // The diagnostic is best effort even when the host cannot schedule its append.
        }
#pragma warning restore CA1031
    }

    private void Write()
    {
#pragma warning disable CA1031 // Ignore diagnostic I/O failures and leave the measured invocation unchanged.
        try
        {
            string json = JsonSerializer.Serialize(new
            {
                latch,
                stdout = _stdout.ToLog(origin),
                stderr = _stderr.ToLog(origin),
                handleSignalledAtLatch = _signalledAtLatch,
                handleSignalledMs = Milliseconds(_handleSignalledAt, origin),
                cleanupEndedMs = Milliseconds(_cleanupEndedAt, origin),
                probe = new
                {
                    beganMs = Milliseconds(_probeBeganAt, origin),
                    wokeMs = Milliseconds(_probeWokeAt, origin),
                    wakeLateMs = _probeWokeAt == 0 ? (double?)null :
                        Math.Max(0, Stopwatch.GetElapsedTime(_probeBeganAt, _probeWokeAt).TotalMilliseconds - 50),
                    failed = _probeFailed,
                },
            });
            lock (AppendGate)
            {
                File.AppendAllText(path, json + Environment.NewLine);
            }
        }
        catch (Exception)
        {
            // A missing directory, sharing violation, or full disk must not affect the diagnostic target.
        }
#pragma warning restore CA1031
    }

    internal static double? Milliseconds(long timestamp, long origin) =>
        timestamp == 0 ? null : (timestamp - origin) * 1000.0 / Stopwatch.Frequency;

}
