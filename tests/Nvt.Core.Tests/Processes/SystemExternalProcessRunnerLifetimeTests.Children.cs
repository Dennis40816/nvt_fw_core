// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;

namespace Nvt.Core.Tests.Processes;

public sealed partial class SystemExternalProcessRunnerLifetimeTests
{
    private readonly ConcurrentBag<Process> _children = [];

    /// <summary>
    /// Ends the children the runners of this test started and waits for them. A child holds its current directory
    /// until Windows signals its process object, so declare the scope after the workspace: it is disposed first.
    /// </summary>
    private ChildScope EndChildrenBeforeCleanup() => new(_children);

    /// <summary>Keeps an own handle to each observed child, then observes it with <paramref name="observe"/>.</summary>
    private Func<Process, CancellationToken, Task> Tracking(Func<Process, CancellationToken, Task> observe) =>
        (process, cancellationToken) =>
        {
            try
            {
                var child = Process.GetProcessById(process.Id);
                _ = child.SafeHandle;
                _children.Add(child);
            }
            catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
            {
                // Already exited.
            }

            return observe(process, cancellationToken);
        };

    private sealed class ChildScope(ConcurrentBag<Process> children) : IDisposable
    {
        public void Dispose()
        {
            while (children.TryTake(out Process? child))
            {
                using (child)
                {
                    try
                    {
                        if (!child.WaitForExit(0))
                        {
                            child.Kill(entireProcessTree: true);
                        }
                    }
                    catch (Exception exception) when (
                        exception is AggregateException or Win32Exception or InvalidOperationException)
                    {
                        // The child is already ending; the wait below still applies.
                    }

                    // A child that outlives this bound makes the workspace cleanup fail and name the directory.
                    _ = child.WaitForExit(_watchdog);
                }
            }
        }
    }
}
