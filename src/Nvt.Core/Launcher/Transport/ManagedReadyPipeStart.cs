// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.ComponentModel;
using System.Diagnostics;
using System.IO.Pipes;
using Nvt.Core.Launcher.Contracts;
using Nvt.Core.Processes;

namespace Nvt.Core.Launcher.Transport;

/// <summary>Starts one contained managed child that reports READY through an inherited anonymous pipe.</summary>
internal static class ManagedReadyPipeStart
{
    /// <summary>Creates the start information with the managed root and state path arguments.</summary>
    /// <param name="executableLease">The held executable to start.</param>
    /// <param name="fullManagedRoot">The managed root, already resolved by the caller.</param>
    /// <param name="fullStatePath">The state path, already resolved by the caller.</param>
    internal static ProcessStartInfo CreateStartInfo(
        IManagedExecutableLaunchLease executableLease,
        string fullManagedRoot,
        string fullStatePath)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = executableLease.ExecutablePath,
            WorkingDirectory = executableLease.WorkingDirectory,
            UseShellExecute = false,
            CreateNoWindow = false,
        };
        startInfo.ArgumentList.Add("--managed-root");
        startInfo.ArgumentList.Add(fullManagedRoot);
        startInfo.ArgumentList.Add("--state-path");
        startInfo.ArgumentList.Add(fullStatePath);
        return startInfo;
    }

    /// <summary>
    /// Starts the child with only the READY pipe and lifetime handles, then releases the local client handle.
    /// </summary>
    /// <param name="startInfo">The prepared start information.</param>
    /// <param name="executableLease">The held executable, validated again inside the start gate.</param>
    /// <param name="pipe">The READY pipe whose client handle the child inherits.</param>
    /// <param name="readyHandleName">The environment name of the READY handle.</param>
    /// <param name="protocol">The lifetime protocol that names the lifetime handle.</param>
    /// <param name="lifetime">The lifetime lease whose handle the child inherits.</param>
    /// <param name="deadline">The start deadline that must allow creation.</param>
    /// <param name="beforeStartValidation">An optional test hook that runs before the final validation.</param>
    /// <param name="process">
    /// Receives the child as soon as it exists. The caller owns it even when a later step throws,
    /// so the caller can still terminate it.
    /// </param>
    internal static void StartContained(
        ProcessStartInfo startInfo,
        IManagedExecutableLaunchLease executableLease,
        AnonymousPipeServerStream pipe,
        string readyHandleName,
        ManagedLifetimeProtocol protocol,
        ManagedProcessLifetimeLease lifetime,
        ManagedStartDeadline deadline,
        Action<ProcessStartInfo>? beforeStartValidation,
        out Process? process)
    {
        process = null;
        try
        {
            process = ProcessLaunchGate.StartContained(
                startInfo,
                [
                    ProcessInheritedHandle.Parse(
                        readyHandleName,
                        pipe.GetClientHandleAsString()),
                    new ProcessInheritedHandle(
                        protocol.Names.LifetimeHandle,
                        lifetime.InheritedHandleValue),
                ],
                () =>
                {
                    if (deadline.Token.IsCancellationRequested)
                    {
                        return false;
                    }
                    beforeStartValidation?.Invoke(startInfo);
                    return !deadline.Token.IsCancellationRequested &&
                        executableLease.TryValidateForStart() &&
                        deadline.TryBeginCreation();
                });
        }
        finally
        {
            AnonymousPipeCleanup.DisposeLocalClientHandle(pipe);
        }
    }

    /// <summary>Releases the parent's process object without letting a cleanup failure escape.</summary>
    /// <param name="process">The started child, or null when none was started.</param>
    internal static void DisposeProcess(Process? process)
    {
        try
        {
            process?.Dispose();
        }
        catch (Exception exception) when (exception is InvalidOperationException or Win32Exception)
        {
        }
    }
}
