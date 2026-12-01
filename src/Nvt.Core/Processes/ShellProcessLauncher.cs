// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Diagnostics;

namespace Nvt.Core.Processes;

/// <summary>Activates shell targets without holding the process launch gate.</summary>
/// <remarks>
/// Shell activation can wait for user interaction. This boundary accepts no inherited-handle list;
/// callers that need explicit handle inheritance must use <see cref="ProcessLaunchGate.StartContained(ProcessStartInfo, IReadOnlyList{ProcessInheritedHandle})"/>.
/// </remarks>
internal static class ShellProcessLauncher
{
    internal static Process? Start(ProcessStartInfo startInfo)
    {
        ArgumentNullException.ThrowIfNull(startInfo);
        if (!startInfo.UseShellExecute ||
            startInfo.RedirectStandardInput ||
            startInfo.RedirectStandardOutput ||
            startInfo.RedirectStandardError)
        {
            throw new InvalidOperationException("Shell activation requires shell execution and no redirected streams.");
        }

        return Process.Start(startInfo);
    }
}
