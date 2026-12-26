// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.ComponentModel;
using System.Diagnostics;
using System.IO.Pipes;
using System.Text;
using Nvt.Core.Launcher.Contracts;
using Nvt.Core.Launcher.Coordination;

namespace Nvt.Core.Launcher.Transport;

/// <summary>Windows process adapter with an inherited one-use anonymous ready pipe.</summary>
public sealed class AnonymousPipeManagedApplicationProcess : IManagedApplicationProcess
{
    private readonly ApplicationProtocol _protocol;
    private readonly IManagedProcessTermination _termination;
    private readonly ManagedProcessStartHooks _hooks;

    /// <summary>Creates an adapter with explicit product protocol names, READY ceiling, state path, and Job namespace.</summary>
    /// <param name="descriptor">Product-supplied executable and protocol names.</param>
    /// <param name="maximumReadyLineCharacters">Positive decoded-character ceiling; the retained adapter supplies its frozen value.</param>
    /// <param name="statePath">Exact version-state path supplied by the retained adapter.</param>
    /// <param name="lifetimeJobNamePrefix">Exact named-Job prefix supplied by the retained adapter.</param>
    public AnonymousPipeManagedApplicationProcess(
        ProductDescriptor descriptor,
        int maximumReadyLineCharacters,
        string statePath,
        string lifetimeJobNamePrefix)
        : this(descriptor, maximumReadyLineCharacters, statePath, lifetimeJobNamePrefix,
            ManagedProcessTermination.Instance)
    {
    }

    internal AnonymousPipeManagedApplicationProcess(
        ProductDescriptor descriptor,
        int maximumReadyLineCharacters,
        string statePath,
        string lifetimeJobNamePrefix,
        IManagedProcessTermination termination,
        ManagedProcessStartHooks? hooks = null)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumReadyLineCharacters);
        _protocol = new(new ManagedLifetimeProtocol(descriptor.ProtocolNames, lifetimeJobNamePrefix),
            Path.GetFullPath(statePath), maximumReadyLineCharacters);
        _termination = termination ?? throw new ArgumentNullException(nameof(termination));
        _hooks = hooks ?? new();
    }

    /// <inheritdoc />
    public ValueTask<ManagedProcessLifetimeStatus> GetLifetimeStatusAsync(
        string managedRoot,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(managedRoot);
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult(ManagedProcessLifetimeLease.GetStatus(
            _protocol.Lifetime,
            _protocol.StatePath,
            ManagedProcessLifetimeKind.Application));
    }

    /// <inheritdoc />
    public async ValueTask<ManagedProcessStartResult> StartUntilReadyAsync(
        string managedRoot,
        ManagedAppVersion version,
        IManagedExecutableLaunchLease executableLease,
        TimeSpan readyDeadline,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(managedRoot);
        ArgumentNullException.ThrowIfNull(executableLease);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(readyDeadline, TimeSpan.Zero);
        var deadline = new ManagedStartDeadline(readyDeadline, cancellationToken, _hooks.DeadlineSignal);
        return await deadline.RunAsync(
            () => StartCoreAsync(managedRoot, version, executableLease, deadline, cancellationToken),
            static () => new(ManagedProcessStartOutcome.TerminationUnconfirmed, null),
            cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task<ManagedProcessStartResult> StartCoreAsync(
        string managedRoot,
        ManagedAppVersion version,
        IManagedExecutableLaunchLease executableLease,
        ManagedStartDeadline deadline,
        CancellationToken cancellationToken)
    {
        Process? process = null;
        ManagedProcessLifetimeLease? lifetime = null;
        try
        {
            deadline.Token.ThrowIfCancellationRequested();
            lifetime = ManagedProcessLifetimeLease.TryAcquire(
                _protocol.Lifetime,
                _protocol.StatePath,
                ManagedProcessLifetimeKind.Application);
            _hooks.AfterLifetimeAcquisition?.Invoke();
            if (lifetime is null)
            {
                return new(ManagedProcessStartOutcome.TerminationUnconfirmed, null);
            }
            deadline.Token.ThrowIfCancellationRequested();
            using var pipe = new AnonymousPipeServerStream(
                PipeDirection.In,
                HandleInheritability.None);
            StartChild(managedRoot, version, executableLease, lifetime, pipe, deadline, out process);
            if (process is null)
            {
                return new(ManagedProcessStartOutcome.StartFailed, null);
            }

            return await ReadReadyAsync(process, lifetime, pipe, version, deadline).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return process is null
                ? new(ManagedProcessStartOutcome.ReadyTimeout, null)
                : Terminate(process, lifetime!, ManagedProcessStartOutcome.ReadyTimeout);
        }
        catch (OperationCanceledException)
        {
            if (process is not null)
            {
                _ = _termination.ConfirmExited(process);
                _ = lifetime?.TerminateTreeAndConfirmEmpty(ManagedProcessTermination.DefaultWaitTimeout);
            }
            throw;
        }
        catch (DecoderFallbackException)
        {
            return process is not null
                ? Terminate(process, lifetime!, ManagedProcessStartOutcome.InvalidReadySignal)
                : new(ManagedProcessStartOutcome.InvalidReadySignal, null);
        }
        catch (Exception exception) when (exception is
            IOException or UnauthorizedAccessException or InvalidOperationException or Win32Exception)
        {
            return process is not null
                ? Terminate(process, lifetime!, ManagedProcessStartOutcome.StartFailed)
                : new(ManagedProcessStartOutcome.StartFailed, null);
        }
        finally
        {
            AnonymousPipeManagedLauncherProcess.DisposeProcess(process);
            lifetime?.Dispose();
        }
    }

    private void StartChild(
        string managedRoot, ManagedAppVersion version,
        IManagedExecutableLaunchLease executableLease, ManagedProcessLifetimeLease lifetime,
        AnonymousPipeServerStream pipe, ManagedStartDeadline deadline, out Process? process)
    {
        ProcessStartInfo startInfo = AnonymousPipeProcessStart.CreateStartInfo(
            executableLease.ExecutablePath, executableLease.WorkingDirectory,
            Path.GetFullPath(managedRoot), _protocol.StatePath);
        startInfo.Environment[_protocol.Lifetime.Names.ApplicationReadyHandle] = pipe.GetClientHandleAsString();
        startInfo.Environment[_protocol.Lifetime.Names.ExpectedApplicationVersion] = version.ToString();
        lifetime.ApplyInheritedContext(startInfo);
        AnonymousPipeProcessStart.Start(startInfo, pipe,
            _protocol.Lifetime.Names.ApplicationReadyHandle, _protocol.Lifetime,
            lifetime, executableLease, deadline, _hooks, out process);
    }

    private async Task<ManagedProcessStartResult> ReadReadyAsync(
        Process process, ManagedProcessLifetimeLease lifetime, AnonymousPipeServerStream pipe,
        ManagedAppVersion version, ManagedStartDeadline deadline)
    {
        string? ready = await AnonymousPipeProcessStart.ReadSignalAsync(
            process, pipe, _protocol.MaximumReadyLineCharacters, bufferSize: 256, deadline.Token).ConfigureAwait(false);
        deadline.Token.ThrowIfCancellationRequested();
        return ready switch
        {
            { Length: 0 } => Terminate(process, lifetime, ManagedProcessStartOutcome.ExitedBeforeReady),
            _ when string.Equals(ready, $"READY:{version}", StringComparison.Ordinal) =>
                lifetime.TryReleaseAcceptedTree()
                    ? new(ManagedProcessStartOutcome.Ready, null)
                    : Terminate(process, lifetime, ManagedProcessStartOutcome.StartFailed),
            _ => Terminate(process, lifetime, ManagedProcessStartOutcome.InvalidReadySignal),
        };
    }

    private ManagedProcessStartResult Terminate(
        Process process,
        ManagedProcessLifetimeLease lifetime,
        ManagedProcessStartOutcome confirmedOutcome)
    {
        ManagedProcessTerminationResult termination = _termination.ConfirmExited(process);
        bool treeExited = lifetime.TerminateTreeAndConfirmEmpty(ManagedProcessTermination.DefaultWaitTimeout);
        return termination.IsExitConfirmed && treeExited
            ? new(confirmedOutcome, termination.ExitCode)
            : new(ManagedProcessStartOutcome.TerminationUnconfirmed, null);
    }

    private sealed record ApplicationProtocol(
        ManagedLifetimeProtocol Lifetime,
        string StatePath,
        int MaximumReadyLineCharacters);

}
