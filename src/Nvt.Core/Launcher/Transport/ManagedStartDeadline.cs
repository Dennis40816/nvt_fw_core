// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace Nvt.Core.Launcher.Transport;

/// <summary>Bounds a managed start, including its synchronous contained-launch preparation.</summary>
internal sealed class ManagedStartDeadline
{
    private static TimeSpan CleanupWaitTimeout =>
        2 * ManagedProcessTermination.DefaultWaitTimeout;
    private readonly CancellationTokenSource _expiry;
    private readonly CancellationTokenSource _deadline;
    private readonly TimeProvider _time;
    // Guard: Interlocked writes and Volatile reads. The worker owns creation and cleanup.
    private int _creationStarted;

    internal ManagedStartDeadline(
        TimeSpan readyDeadline,
        CancellationToken cancellationToken,
        CancellationToken testDeadlineSignal = default)
        : this(readyDeadline, TimeProvider.System, cancellationToken, testDeadlineSignal)
    {
    }

    // The time provider drives the ready deadline and the cleanup wait. Tests pass a manual clock.
    internal ManagedStartDeadline(
        TimeSpan readyDeadline,
        TimeProvider timeProvider,
        CancellationToken cancellationToken,
        CancellationToken testDeadlineSignal = default)
    {
        _time = timeProvider;
        _expiry = CreateExpiry(readyDeadline, timeProvider);
        try
        {
            _deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, testDeadlineSignal, _expiry.Token);
        }
        catch
        {
            // A disposed caller token source makes the link fail. The expiry timer must not outlive the failed constructor.
            _expiry.Dispose();
            throw;
        }
    }

    internal CancellationToken Token => _deadline.Token;

    // Called inside the global process-start gate, after the final repository validation.
    internal bool TryBeginCreation()
    {
        if (Token.IsCancellationRequested)
        {
            return false;
        }
        _ = Interlocked.Exchange(ref _creationStarted, 1);
        return !Token.IsCancellationRequested;
    }

    internal async Task<TResult> RunAsync<TResult>(
        Func<Task<TResult>> start,
        Func<TResult> terminationUnconfirmed,
        CancellationToken cancellationToken)
    {
        Task<TResult> worker = Task.Run(start);
        try
        {
            TResult result = await worker.WaitAsync(Token).ConfigureAwait(false);
            if (Volatile.Read(ref _creationStarted) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }
            return result;
        }
        catch (OperationCanceledException) when (Token.IsCancellationRequested)
        {
            // Once native creation began, its worker owns the terminal result.
            // READY may have been accepted just before cancellation; discarding
            // that result would leave a live accepted child without a state commit.
            // Before creation, wait for lease release with the same bound, then
            // preserve caller cancellation even if the worker returns a result.
            bool cancelledBeforeCreation = cancellationToken.IsCancellationRequested &&
                Volatile.Read(ref _creationStarted) == 0;
            try
            {
                TResult result = await worker.WaitAsync(
                        CleanupWaitTimeout,
                        _time,
                        CancellationToken.None)
                    .ConfigureAwait(false);
                if (!cancelledBeforeCreation)
                {
                    return result;
                }
            }
            catch (OperationCanceledException) when (cancelledBeforeCreation)
            {
                // The worker has completed its pre-creation cleanup.
            }
            catch (TimeoutException)
            {
                if (!cancelledBeforeCreation)
                {
                    return terminationUnconfirmed();
                }
            }
            throw;
        }
        finally
        {
            if (worker.IsCompleted)
            {
                Release();
            }
            else
            {
                _ = worker.ContinueWith(
                    completed =>
                    {
                        _ = completed.Exception;
                        Release();
                    },
                    CancellationToken.None,
                    TaskContinuationOptions.ExecuteSynchronously,
                    TaskScheduler.Default);
            }
        }
    }

    // The expiry source keeps the BCL timer range: -1 is infinite and 4294967294 ms is the inclusive maximum.
    // Release disposes it. This type is not IDisposable because RunAsync owns the whole lifetime.
    private static CancellationTokenSource CreateExpiry(TimeSpan readyDeadline, TimeProvider timeProvider) =>
        new(readyDeadline, timeProvider);

    private void Release()
    {
        _deadline.Dispose();
        _expiry.Dispose();
    }
}
