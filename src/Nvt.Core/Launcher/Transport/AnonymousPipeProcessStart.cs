// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Diagnostics;
using System.IO.Pipes;
using Nvt.Core.Launcher.Contracts;
using Nvt.Core.Processes;

namespace Nvt.Core.Launcher.Transport;

/// <summary>Composes managed child arguments, starts contained processes and reads their startup signals.</summary>
internal static class AnonymousPipeProcessStart
{
    // Paths are normalized by each caller at its existing authority boundary.
    internal static ProcessStartInfo CreateStartInfo(
        string executable, string workingDirectory, string managedRoot, string statePath)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = executable,
            WorkingDirectory = workingDirectory,
            UseShellExecute = false,
            CreateNoWindow = false,
        };
        startInfo.ArgumentList.Add("--managed-root");
        startInfo.ArgumentList.Add(managedRoot);
        startInfo.ArgumentList.Add("--state-path");
        startInfo.ArgumentList.Add(statePath);
        return startInfo;
    }

    internal static void Start(
        ProcessStartInfo startInfo,
        AnonymousPipeServerStream pipe,
        string readyHandleName,
        ManagedLifetimeProtocol protocol,
        ManagedProcessLifetimeLease lifetime,
        IManagedExecutableLaunchLease executableLease,
        ManagedStartDeadline deadline,
        ManagedProcessStartHooks hooks,
        out Process? ownedProcess)
    {
        try
        {
            // Write directly into caller ownership before any post-create hook can throw.
            ownedProcess = ProcessLaunchGate.StartContained(
                startInfo,
                [
                    ProcessInheritedHandle.Parse(readyHandleName, pipe.GetClientHandleAsString()),
                    new ProcessInheritedHandle(protocol.Names.LifetimeHandle, lifetime.InheritedHandleValue),
                ],
                () =>
                {
                    if (deadline.Token.IsCancellationRequested)
                    {
                        return false;
                    }
                    hooks.BeforeStartValidation?.Invoke(startInfo);
                    return !deadline.Token.IsCancellationRequested &&
                        executableLease.TryValidateForStart() &&
                        deadline.TryBeginCreation();
                });
        }
        finally
        {
            AnonymousPipeCleanup.DisposeLocalClientHandle(pipe);
        }
        if (ownedProcess is not null)
        {
            hooks.AfterProcessCreation?.Invoke();
        }
        deadline.Token.ThrowIfCancellationRequested();
    }

    internal static async Task<string?> ReadSignalAsync(
        Process process, AnonymousPipeServerStream pipe, int maximumCharacters, int bufferSize,
        CancellationToken cancellationToken)
    {
        // Exit can precede delivery of the last write. Bound the wait even if a pipe read is still blocked.
        string? signal = await BoundedUtf8LineReader.ReadAsync(pipe, maximumCharacters, bufferSize, cancellationToken)
            .WaitAsync(cancellationToken).ConfigureAwait(false);
        if (signal is { Length: 0 })
        {
            // An empty pipe can close before the exit code is available.
            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
        }
        return signal;
    }
}
