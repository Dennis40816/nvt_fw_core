// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Diagnostics;

namespace Nvt.Core.Processes;

/// <summary>Production behavior plus the narrow seams tests use to inject faults, blocking, ordering and limits.</summary>
/// <remarks>
/// <see cref="Time"/> supplies every cleanup timestamp and delay, so a test can drive the deadlines with a manual clock
/// instead of waiting for real time. <see cref="ScheduleTermination"/> starts the single termination work item; a test
/// can run it inline, so its completion does not depend on thread-pool scheduling.
/// </remarks>
internal sealed record ExternalProcessRunnerSeams(
    ExternalProcessCleanupTiming Timing,
    Action<Process> TerminateTree,
    Func<TextReader, CancellationToken, Task<BoundedProcessOutput>> Drain,
    Func<Process, CancellationToken, Task> ObserveExit,
    Action<ExternalProcessRunnerPhase>? Observe,
    ExternalProcessCapacity Capacity,
    Action<IDisposable> DisposeResource,
    TimeProvider Time,
    Func<Func<bool>, Task<bool>> ScheduleTermination)
{
    internal static ExternalProcessRunnerSeams Production { get; } = new(
        ExternalProcessCleanupTiming.Default,
        static process => process.Kill(entireProcessTree: true),
        BoundedProcessOutputReader.DrainProcessStreamAsync,
        ObserveProcessExitAsync,
        Observe: null,
        new ExternalProcessCapacity(ExternalProcessCapacity.DefaultLimit),
        static resource => resource.Dispose(),
        TimeProvider.System,
        static termination => Task.Run(termination));

    private const int CancellationCheckMilliseconds = 50;

    /// <summary>Completes when the child has exited and, on Windows, its process object is signaled.</summary>
    /// <remarks>
    /// <see cref="Process.WaitForExitAsync"/> can complete as soon as the exit code is readable. Windows signals the
    /// process object later, when teardown has closed the child's handles, including its ends of the output pipes. An
    /// exit reported in between starts the held-output grace for a child that still owns those pipes.
    /// <see cref="Process.WaitForExit(int)"/> waits on the process object itself.
    /// </remarks>
    private static async Task ObserveProcessExitAsync(Process process, CancellationToken cancellationToken)
    {
        await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
        if (!OperatingSystem.IsWindows() || process.WaitForExit(0))
        {
            return;
        }

        // A dedicated thread, like the output drains: a busy thread pool cannot delay the report. The wait returns as
        // soon as the object is signaled; the interval only bounds how late a cancellation is seen.
        await Task.Factory.StartNew(
                () =>
                {
                    while (!process.WaitForExit(CancellationCheckMilliseconds))
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                    }
                },
                cancellationToken,
                TaskCreationOptions.LongRunning,
                TaskScheduler.Default)
            .ConfigureAwait(false);
    }
}
