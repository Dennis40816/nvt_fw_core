// Copyright (c) 2026 Dennis Liu
// SPDX-License-Identifier: MIT

namespace Nvt.Core.Progress;

/// <summary>
/// Owns one observable background operation. Work runs on the thread pool.
/// Cancellation suppresses results, and job identity checks reject progress from completed jobs.
/// </summary>
/// <typeparam name="TProgress">The caller's progress reference type.</typeparam>
/// <typeparam name="TResult">The caller's result reference type.</typeparam>
public sealed class BackgroundJobService<TProgress, TResult>
    where TProgress : class
    where TResult : class
{
    // The gate protects the active job, identity counter, snapshot, and completion flags.
    private readonly object gate = new();
    private ActiveJob? _active;
    private long nextJobId;
    private BackgroundJobSnapshot<TProgress, TResult> _snapshot = new(0, BackgroundJobStatus.Idle);

    // Read under gate, before completion replaces the cancelling snapshot with a terminal snapshot.
    private bool CancelRequested => _snapshot.Status == BackgroundJobStatus.Cancelling;

    /// <summary>Gets the current snapshot under the service lock.</summary>
    public BackgroundJobSnapshot<TProgress, TResult> Snapshot
    {
        get
        {
            lock (gate) return _snapshot;
        }
    }

    /// <summary>Gets whether the current job is running or cancelling.</summary>
    public bool IsActive => Snapshot.IsActive;

    /// <summary>Starts one operation and reports its initial snapshot before scheduling the work.</summary>
    /// <param name="operation">The operation that receives the job token and inline progress reporter.</param>
    /// <param name="initialProgress">The progress stored in the initial running snapshot.</param>
    /// <param name="observer">The snapshot observer. Its exceptions are ignored.</param>
    /// <returns>The admitted job's identity and completion task.</returns>
    /// <exception cref="ArgumentNullException">The operation is null.</exception>
    /// <exception cref="InvalidOperationException">A job is already active.</exception>
    public BackgroundJobHandle<TProgress, TResult> Start(
        Func<CancellationToken, IProgress<TProgress>, Task<TResult>> operation,
        TProgress? initialProgress = null,
        IProgress<BackgroundJobSnapshot<TProgress, TResult>>? observer = null)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ActiveJob job;
        BackgroundJobSnapshot<TProgress, TResult> started;
        lock (gate)
        {
            if (_active is not null)
                throw new InvalidOperationException("A background job is already active.");
            nextJobId = checked(nextJobId + 1);
            job = new ActiveJob(nextJobId, new CancellationTokenSource(), observer);
            _active = job;
            started = new BackgroundJobSnapshot<TProgress, TResult>(
                job.JobId,
                BackgroundJobStatus.Running,
                initialProgress);
            _snapshot = started;
        }
        SafeReport(observer, started);
        var completion = Task.Run(() => RunAsync(job, operation, observer));
        return new BackgroundJobHandle<TProgress, TResult>(job.JobId, completion);
    }

    /// <summary>Requests cancellation once. The job remains active until its operation finishes.</summary>
    /// <returns>True for the first request; false when idle or already cancelling.</returns>
    /// <exception cref="AggregateException">A cancellation callback throws. The request remains in effect.</exception>
    public bool Cancel()
    {
        BackgroundJobSnapshot<TProgress, TResult> cancelling;
        IProgress<BackgroundJobSnapshot<TProgress, TResult>>? observer;
        ActiveJob job;
        lock (gate)
        {
            if (_active is null || CancelRequested)
                return false;
            _snapshot = _snapshot with { Status = BackgroundJobStatus.Cancelling };
            cancelling = _snapshot;
            observer = _active.Observer;
            job = _active;
        }
        SafeReport(observer, cancelling);
        try
        {
            job.Cancellation.Cancel();
        }
        finally
        {
            var dispose = false;
            lock (gate)
            {
                job.CancelCallFinished = true;
                dispose = job.CompletionFinished;
            }
            if (dispose) job.Cancellation.Dispose();
        }
        return true;
    }

    private async Task<BackgroundJobSnapshot<TProgress, TResult>> RunAsync(
        ActiveJob job,
        Func<CancellationToken, IProgress<TProgress>, Task<TResult>> operation,
        IProgress<BackgroundJobSnapshot<TProgress, TResult>>? observer)
    {
        var progress = new InlineProgress<TProgress>(item => ReportProgress(job.JobId, item, observer));
        TResult? result = null;
        Exception? error = null;
        try
        {
            result = await operation(job.Cancellation.Token, progress).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (job.Cancellation.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            error = exception;
        }

        var publish = false;
        var dispose = false;
        BackgroundJobSnapshot<TProgress, TResult> completed;
        lock (gate)
        {
            // Keep the request through this transition so disposal still waits for Cancel to return.
            var cancelRequested = CancelRequested;
            completed = cancelRequested || job.Cancellation.IsCancellationRequested
                ? new BackgroundJobSnapshot<TProgress, TResult>(job.JobId, BackgroundJobStatus.Cancelled, _snapshot.Progress)
                : error is not null
                    ? new BackgroundJobSnapshot<TProgress, TResult>(job.JobId, BackgroundJobStatus.Failed, _snapshot.Progress, Error: error)
                    : new BackgroundJobSnapshot<TProgress, TResult>(job.JobId, BackgroundJobStatus.Succeeded, _snapshot.Progress, result);
            if (_active?.JobId == job.JobId)
            {
                _snapshot = completed;
                _active = null;
                publish = true;
            }
            job.CompletionFinished = true;
            dispose = !cancelRequested || job.CancelCallFinished;
        }
        if (dispose) job.Cancellation.Dispose();
        if (publish) SafeReport(observer, completed);
        return completed;
    }

    private void ReportProgress(
        long jobId,
        TProgress progress,
        IProgress<BackgroundJobSnapshot<TProgress, TResult>>? observer)
    {
        BackgroundJobSnapshot<TProgress, TResult>? update = null;
        lock (gate)
        {
            if (_active?.JobId != jobId || !_snapshot.IsActive) return;
            _snapshot = _snapshot with { Progress = progress };
            update = _snapshot;
        }
        SafeReport(observer, update);
    }

    private static void SafeReport(
        IProgress<BackgroundJobSnapshot<TProgress, TResult>>? observer,
        BackgroundJobSnapshot<TProgress, TResult>? update)
    {
        if (observer is null || update is null) return;
        try
        {
            observer.Report(update);
        }
        catch
        {
            // Progress presentation must never fail or cancel the underlying job.
        }
    }

    private sealed class ActiveJob(
        long jobId,
        CancellationTokenSource cancellation,
        IProgress<BackgroundJobSnapshot<TProgress, TResult>>? observer)
    {
        public long JobId { get; } = jobId;
        public CancellationTokenSource Cancellation { get; } = cancellation;
        public IProgress<BackgroundJobSnapshot<TProgress, TResult>>? Observer { get; } = observer;
        public bool CancelCallFinished { get; set; }
        public bool CompletionFinished { get; set; }
    }

    private sealed class InlineProgress<T>(Action<T> report) : IProgress<T>
    {
        public void Report(T value) => report(value);
    }
}
