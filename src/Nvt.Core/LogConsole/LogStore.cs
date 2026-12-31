// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using System.Diagnostics;

namespace Nvt.Core.LogConsole;

/// <summary>A bounded single-writer store with immutable published versions.</summary>
public sealed class LogStore : IDisposable
{
    private readonly object _gate = new();
    private readonly int _maxEntries;
    private readonly long _maxCharacters;
    private readonly long _maxPendingCharacters;
    private readonly TimeProvider _clock;
    private readonly Action<Action> _schedule;
    private readonly Func<ILogTextContent, ulong> _fingerprint;
    // Internal fault injection at the writer steps that can fail. Null in production.
    private readonly Action<WriterStep>? _writerStep;
    // _gate protects admission, ownership collections, reader fences, generation, subscriptions,
    // readiness, notification requests and the published reference. Ownership moves from queues
    // to _inFlight until successful publication or completed disposal, including deferred unpublished cleanup.
    private LinkedList<Work> _pending = new();
    private Queue<Work> _discarded = new();
    private readonly HashSet<ContentOwner> _inFlight = [];
    private long _rejectedCount;
    private readonly LinkedList<SnapshotWaiter> _snapshotWaiters = new();
    private Queue<(ContentOwner Owner, Action Dispose)> _cleanup = new();
    private readonly ConsoleGeneration _generation = new();
    private long _nextSequence;
    private bool _disposed;
    private bool _ready;
    // Coalesced explicit wakes are acknowledged before an attempt, never after its failure.
    private bool _notificationRequested;
    private EventHandler<LogChangeSet>? _changed;
    private PublishedState _published = new(0, 0, 0, 0, [], []);
    // Interlocked owns scheduling. It remains set through all writer callbacks and cleanup.
    private int _writerScheduled;
    // Volatile identifies synchronous writer callbacks, which must not wait for this writer.
    private int _writerThreadId;
    // Only the writer accesses the ring, groups, history and publication cursor below.
    private readonly Queue<StoredEntry> _entries = new();
    private readonly Dictionary<GroupKey, List<Group>> _groups = [];
    private readonly Queue<ChangeMarker> _history = new();
    // Set when an Apply step fails after the ring may have changed; cleared when a publication is installed.
    // The next writer turn then publishes a reset, because the failed step lost its removal IDs.
    private bool _resetRequired;
    private long _writerGeneration;
    private long _version;
    private long _lastSequence;
    private long _evictedCount;
    private long _notifiedVersion;

    /// <summary>Creates a store. Writing starts immediately; SetReady gates only Changed.</summary>
    /// <param name="maxEntries">The independent retained event limit.</param>
    /// <param name="maxCharacters">The independent retained resident UTF-16 limit.</param>
    /// <param name="maxPendingCharacters">The unpublished owned UTF-16 limit, including discarded
    /// content until writer disposal completes. Full admission rejects new writes. Unpublished handles
    /// also have a limit of maxEntries. Published content uses the ring limits; final release of
    /// published snapshot content is excluded. Lease holders must dispose their snapshots and projections.</param>
    /// <param name="clock">The timestamp clock. Defaults to TimeProvider.System.</param>
    /// <param name="schedule">A nonblocking writer scheduler, invoked off the producer thread.</param>
    public LogStore(int maxEntries = 10_000, long maxCharacters = 4 * 1024 * 1024,
        long maxPendingCharacters = 256 * 1024, TimeProvider? clock = null, Action<Action>? schedule = null)
        : this(maxEntries, maxCharacters, maxPendingCharacters, clock, schedule, LogText.Fingerprint) { }

    internal LogStore(int maxEntries, long maxCharacters, long maxPendingCharacters, TimeProvider? clock,
        Action<Action>? schedule, Func<ILogTextContent, ulong> fingerprint, Action<WriterStep>? writerStep = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxEntries);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxCharacters);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxPendingCharacters);
        _maxEntries = maxEntries;
        _maxCharacters = maxCharacters;
        _maxPendingCharacters = maxPendingCharacters;
        _clock = clock ?? TimeProvider.System;
        _schedule = schedule ?? (static action => action());
        _fingerprint = fingerprint;
        _writerStep = writerStep;
    }

    /// <summary>Delivers a scoped delta after publication, outside every lock.</summary>
    public event EventHandler<LogChangeSet> Changed
    {
        add { lock (_gate) { ThrowIfDisposed(); _changed += value; } }
        remove { lock (_gate) _changed -= value; }
    }

    // Observe the actual delegate list under its existing gate for composed lifecycle tests.
    internal int ChangedSubscriberCount { get { lock (_gate) return _changed?.GetInvocationList().Length ?? 0; } }

    /// <summary>Gets the immediate generation fence for queued and asynchronous work.</summary>
    public long Generation { get { lock (_gate) return _generation.Value; } }

    /// <summary>Gets the lifetime number of rejected Add or AddBatch calls, including stale batches.
    /// Each rejected batch counts once. Clear does not reset this count. Ring evictions are separate.</summary>
    public long RejectedCount { get { lock (_gate) return _rejectedCount; } }

    /// <summary>Enqueues in-memory text and returns its stable ID, or 0 if capacity rejects it.</summary>
    /// <remarks>Capacity rejection consumes no ID, raises no Changed event, and throws no exception.</remarks>
    public long Add(LogLevel level, string sourceId, string message, DateTimeOffset? timestamp = null)
    {
        ArgumentNullException.ThrowIfNull(message);
        return Add(new LogWrite(level, sourceId, new InMemoryLogTextContent(message), timestamp));
    }

    /// <summary>Prepares and enqueues content, transferring ownership only on acceptance.</summary>
    /// <returns>The stable positive ID, or the invalid ID 0 on capacity rejection.</returns>
    /// <remarks>Rejection consumes no ID, raises no Changed event, and throws no exception.
    /// Rejected content remains caller-owned; the store never disposes it.</remarks>
    public long Add(LogWrite write)
    {
        lock (_gate) ThrowIfDisposed();
        var prepared = Prepare(write);
        Enqueue(null, [prepared], out var id);
        return id;
    }

    /// <summary>Prepares a bounded batch outside locks, then admits the whole batch in one lock hold.</summary>
    /// <returns>True on acceptance; false on capacity or generation rejection.</returns>
    /// <remarks>A stale batch is not enumerated. Preparation stops at the first input exceeding a
    /// pending limit. Rejection transfers no ownership, consumes no IDs, raises no Changed event,
    /// and throws no exception. The caller retains all content, including any unenumerated suffix.
    /// Enumeration or preparation exceptions also transfer nothing.</remarks>
    public bool AddBatch(long generation, IEnumerable<LogWrite> writes)
    {
        ArgumentNullException.ThrowIfNull(writes);
        lock (_gate)
        {
            ThrowIfDisposed();
            if (!_generation.IsCurrent(generation)) { _rejectedCount++; return false; }
        }
        var prepared = new List<PreparedWrite>();
        long characters = 0;
        foreach (var write in writes)
        {
            if (prepared.Count == _maxEntries) return RejectBatch();
            var item = Prepare(write);
            if (item.Owner.ResidentCharacters > _maxPendingCharacters - characters) return RejectBatch();
            characters += item.Owner.ResidentCharacters;
            prepared.Add(item);
        }
        return Enqueue(generation, prepared, out _);

        bool RejectBatch()
        {
            lock (_gate)
            {
                ThrowIfDisposed();
                _rejectedCount++;
                return false;
            }
        }
    }

    private bool Enqueue(long? generation, IReadOnlyList<PreparedWrite> prepared, out long id)
    {
        lock (_gate)
        {
            ThrowIfDisposed();
            id = 0;
            var usage = PendingUsage;
            if (generation.HasValue && !_generation.IsCurrent(generation.Value)
                || prepared.Count > _maxEntries - usage.Handles
                || prepared.Sum(item => (long)item.Owner.ResidentCharacters) > _maxPendingCharacters - usage.Characters)
            {
                _rejectedCount++;
                return false;
            }
            foreach (var item in prepared)
            {
                id = checked(++_nextSequence);
                _pending.AddLast(new Work(_generation.Value, id, AdmissionFence, item));
            }
        }
        if (prepared.Count != 0) WakeWriter();
        return true;
    }

    // Read only under _gate. Each accepted write advances sequence; each Clear advances generation.
    private long AdmissionFence => checked(_nextSequence + _generation.Value);

    // Derived diagnostic also used by admission. Never call app metadata under _gate.
    internal (int Handles, long Characters) PendingUsage
    {
        get
        {
            lock (_gate)
            {
                var owners = _pending.Concat(_discarded).Where(item => item.Write is not null)
                    .Select(item => item.Write!.Owner).Concat(_inFlight);
                return (owners.Count(), owners.Sum(owner => (long)owner.ResidentCharacters));
            }
        }
    }

    /// <summary>Advances generation immediately and queues an atomic writer reset.</summary>
    public void Clear()
    {
        lock (_gate)
        {
            ThrowIfDisposed();
            _generation.Advance();
            foreach (var item in _pending) if (item.Write is not null) _discarded.Enqueue(item);
            _pending.Clear();
            _pending.AddLast(new Work(_generation.Value, _nextSequence, AdmissionFence, null));
        }
        WakeWriter();
    }

    /// <summary>Captures the last published version without waiting for the writer.</summary>
    /// <remarks>Accepted writes and Clear may not yet be published. Use CaptureLatestAsync
    /// before export or copy when all previously admitted operations must be covered.</remarks>
    public LogSnapshot CaptureSnapshot()
    {
        var capturedAt = _clock.GetUtcNow().ToUniversalTime();
        var state = AcquirePublished();
        try { return state.Capture(capturedAt); }
        finally { state.Release(); }
    }

    /// <summary>Asynchronously captures a publication covering every Add and Clear admitted before this call.</summary>
    /// <remarks>Never blocks a thread. Cancellation or store disposal cancels a pending wait.
    /// A call after Dispose throws ObjectDisposedException. A writer failure
    /// faults outstanding waits with its original exception. On the writer thread, including Changed
    /// and content Dispose callbacks, returns the current publication without waiting for itself.
    /// The caller must dispose the returned snapshot.</remarks>
    public async ValueTask<LogSnapshot> CaptureLatestAsync(CancellationToken cancellationToken = default)
    {
        PublishedState state;
        SnapshotWaiter? waiter = null;
        lock (_gate)
        {
            ThrowIfDisposed();
            cancellationToken.ThrowIfCancellationRequested();
            if (_published.Admission >= AdmissionFence || Volatile.Read(ref _writerThreadId) == Environment.CurrentManagedThreadId)
            {
                state = _published;
                state.Retain();
            }
            else
            {
                waiter = new SnapshotWaiter(AdmissionFence, new(TaskCreationOptions.RunContinuationsAsynchronously));
                _snapshotWaiters.AddLast(waiter);
                state = null!;
            }
        }
        if (waiter is not null)
        {
            await using var registration = cancellationToken.Register(() =>
            {
                lock (_gate)
                    if (_snapshotWaiters.Remove(waiter)) waiter.Completion.TrySetCanceled(cancellationToken);
            });
            state = await waiter.Completion.Task.ConfigureAwait(false);
        }
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            return state.Capture(_clock.GetUtcNow().ToUniversalTime());
        }
        finally { state.Release(); }
    }

    /// <summary>Gets retained additions and removals from the last published version.</summary>
    public LogChangeSet GetChangesSince(long version)
    {
        var capturedAt = _clock.GetUtcNow().ToUniversalTime();
        var state = AcquirePublished();
        try
        {
            ArgumentOutOfRangeException.ThrowIfNegative(version);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(version, state.Version);
            return state.Changes(version, capturedAt);
        }
        finally { state.Release(); }
    }

    private PublishedState AcquirePublished()
    {
        lock (_gate) { ThrowIfDisposed(); _published.Retain(); return _published; }
    }

    // Read under _gate so the generation and publication belong to the same check.
    private bool IsCurrentGeneration(long generation) =>
        !_disposed && _generation.IsCurrent(generation) && _published.Generation == generation;

    /// <summary>Checks the generation fence and last published state.</summary>
    public bool IsCurrent(long generation)
    {
        lock (_gate) return IsCurrentGeneration(generation);
    }

    internal bool IsCurrent(ConsoleProjection projection)
    {
        lock (_gate) return IsCurrentGeneration(projection.Generation) && _published.Version == projection.Version;
    }

    internal bool IsCopyCurrent(ConsoleProjection projection, ConsoleRow[] rows)
    {
        lock (_gate) return IsCurrentGeneration(projection.Generation)
            && (_published.Version == projection.Version || _published.HasUnchangedRows(projection, rows));
    }

    /// <summary>Also checks retained identity and text revision in the published state.</summary>
    public bool IsCurrent(long generation, long entryId, long textVersion)
    {
        lock (_gate) return IsCurrentGeneration(generation)
            && _published.TextVersions.TryGetValue(entryId, out var version) && version == textVersion;
    }

    /// <summary>Gates Changed delivery. Queued writes are processed regardless of readiness.</summary>
    public void SetReady(bool ready)
    {
        bool wake;
        lock (_gate)
        {
            ThrowIfDisposed();
            _ready = ready;
            wake = ready && (_pending.Count != 0 || _published.Version != _notifiedVersion);
        }
        if (wake) WakeWriter();
    }

    /// <summary>Closes admission and queues writer cleanup. Earlier snapshots remain valid.</summary>
    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            _generation.Advance();
            _changed = null;
            foreach (var waiter in _snapshotWaiters) waiter.Completion.TrySetCanceled();
            _snapshotWaiters.Clear();
        }
        WakeWriter();
    }

    private void WakeWriter()
    {
        lock (_gate)
        {
            _notificationRequested = true;
            if (Interlocked.CompareExchange(ref _writerScheduled, 1, 0) != 0) return;
        }
        // Even an inline scheduler must never put writer callbacks on an Add or Dispose caller.
        ThreadPool.QueueUserWorkItem(_ =>
        {
            try { _schedule(WriteLoop); }
            catch { WriteLoop(); } // A failed scheduler must not enqueue; accepted content still needs cleanup.
        });
    }

    private void QueueCleanup(ContentOwner owner, Action cleanup)
    {
        lock (_gate) _cleanup.Enqueue((owner, cleanup));
        WakeWriter();
    }

    private void WriteLoop()
    {
        LinkedList<Work> work = new();
        Queue<Work> discarded = new();
        Queue<(ContentOwner Owner, Action Dispose)> cleanup = new();
        var released = new List<ILogTextContent>();
        var notificationFailed = false;
        Volatile.Write(ref _writerThreadId, Environment.CurrentManagedThreadId);
        lock (_gate) _notificationRequested = false;
        try
        {
            while (true)
            {
                long generation, admission;
                bool disposed;
                lock (_gate)
                {
                    work = _pending; _pending = new();
                    discarded = _discarded; _discarded = new();
                    foreach (var item in work.Concat(discarded)) if (item.Write is { } write) _inFlight.Add(write.Owner);
                    cleanup = _cleanup; _cleanup = new();
                    generation = _generation.Value;
                    admission = AdmissionFence;
                    disposed = _disposed;
                }
                if (disposed)
                {
                    foreach (var item in work.Concat(discarded)) if (item.Write is { } write) released.Add(write.Owner.TakeInitialLease());
                    work.Clear();
                    discarded.Clear();
                    DetachEntries(released);
                    _history.Clear();
                    PublishedState old;
                    lock (_gate) { old = _published; _published = new(_version, generation, _lastSequence, 0, [], []); }
                    old.Release();
                }
                else Apply(work, discarded, generation, admission, released);
                // Publication always precedes app cleanup and notification.
                foreach (var content in released) RunCallback(content.Dispose);
                released.Clear();
                while (true)
                {
                    while (cleanup.TryDequeue(out var callback))
                    {
                        RunCallback(callback.Dispose);
                        lock (_gate) _inFlight.Remove(callback.Owner);
                    }
                    lock (_gate)
                    {
                        if (_cleanup.Count == 0) break;
                        cleanup = _cleanup; _cleanup = new();
                    }
                }
                if (!disposed && !notificationFailed) notificationFailed = !Notify();
                lock (_gate)
                {
                    if (_pending.Count != 0 || _discarded.Count != 0 || _cleanup.Count != 0 || _disposed && !disposed
                        || !notificationFailed && _ready && !_disposed
                        && _generation.IsCurrent(_published.Generation) && _published.Version != _notifiedVersion) continue;
                    Volatile.Write(ref _writerThreadId, 0);
                    Interlocked.Exchange(ref _writerScheduled, 0);
                    // Wakes during or after a failed attempt belong to the next turn. A failed
                    // clock alone leaves no request, so it cannot cause an automatic retry loop.
                    if (_notificationRequested && !_disposed) WakeWriter();
                    return;
                }
            }
        }
        catch (Exception exception)
        {
            foreach (var content in released) RunCallback(content.Dispose);
            FaultSnapshotWaiters(exception);
            TraceError("LogStore writer failed", exception);
            lock (_gate)
            {
                // Return unconsumed ownership ahead of newer admissions. Owners transferred to cleanup remain
                // charged until disposal. A failed Apply has already stopped charging the owners in the ring.
                foreach (var item in work.Concat(discarded)) if (item.Write is { } write) _inFlight.Remove(write.Owner);
                while (work.Last is { } last) { _pending.AddFirst(last.Value); work.RemoveLast(); }
                _discarded = new Queue<Work>(discarded.Concat(_discarded));
                _cleanup = new Queue<(ContentOwner Owner, Action Dispose)>(cleanup.Concat(_cleanup));
                Interlocked.Exchange(ref _writerScheduled, 0);
                Volatile.Write(ref _writerThreadId, 0);
                if (_disposed || _pending.Count != 0 || _discarded.Count != 0 || _cleanup.Count != 0
                    || _ready && !_disposed && _generation.IsCurrent(_published.Generation)
                    && _published.Version != _notifiedVersion) WakeWriter();
            }
        }
    }

    private void Apply(LinkedList<Work> work, Queue<Work> discarded, long generation, long admission, List<ILogTextContent> released)
    {
        ReleaseDiscardedAndStaleWork(work, discarded, generation, released);
        if (work.Count == 0 && !_resetRequired) return;
        try
        {
            if (work.First is { Value.Write: null })
            {
                var reset = work.First.Value;
                _lastSequence = Math.Max(_lastSequence, reset.Id);
                // The reset leaves the work list only after the old ring has left in full.
                DetachEntries(released);
                work.RemoveFirst();
                _history.Clear();
                _writerGeneration = generation;
                _evictedCount = 0;
                Publish([], true, reset.Admission);
            }
            var hasWrites = work.Count != 0;
            if (hasWrites) _lastSequence = Math.Max(_lastSequence, work.Last!.Value.Id);
            var removed = new List<long>();
            var retained = _entries.Sum(item => (long)item.Owner.ResidentCharacters);
            // Completes an eviction that a failed step interrupted. Otherwise the ring is already within its limits.
            EvictOverCapacity(ref retained, released, removed);
            while (work.First is { } node)
            {
                var item = node.Value;
                var prepared = item.Write!;
                Group? group = null;
                try
                {
                    if (_groups.TryGetValue(prepared.Key, out var bucket))
                        group = bucket.Find(candidate => LogText.Equal(candidate.Members.Peek().Entry.TextContent, prepared.Write.TextContent));
                }
                catch (Exception exception)
                {
                    // A faulty comparison cannot drop an accepted write or count as ring eviction.
                    // Keep it in a separate group when equality cannot be established.
                    TraceError("LogStore comparison callback threw", exception);
                }
                // Allocate first, then commit without allocating, so the ring, the group and the work list change
                // together or not at all. A failure before the commit keeps the write queued for one retry.
                List<Group>? newGroupBucket = null;
                if (group is null)
                {
                    group = new Group(item.Id, prepared.Key);
                    // A failure can leave this bucket empty. Find skips it, and the retry adds the group to it.
                    if (!_groups.TryGetValue(prepared.Key, out newGroupBucket)) _groups.Add(prepared.Key, newGroupBucket = []);
                    newGroupBucket.EnsureCapacity(newGroupBucket.Count + 1);
                }
                _entries.EnsureCapacity(_entries.Count + 1);
                group.Members.EnsureCapacity(group.Members.Count + 1);
                var input = prepared.Write;
                var entry = new LogEntry(item.Id, generation, item.Id, prepared.Timestamp, input.Level, input.SourceId,
                    prepared.Owner.TakeInitialLease(), input.LinkSpans, group.Id);
                Debug.Assert(entry.EntryId == entry.Sequence, "EntryId equals Sequence for store-created entries.");
                var stored = new StoredEntry(entry, _version + 1, group, prepared.Owner);
                _writerStep?.Invoke(WriterStep.BeforeCommit);
                newGroupBucket?.Add(group);
                _entries.Enqueue(stored);
                group.Members.Enqueue(stored);
                work.RemoveFirst();
                retained += prepared.Owner.ResidentCharacters;
                EvictOverCapacity(ref retained, released, removed);
            }
            if (hasWrites || _resetRequired) Publish(removed, false, admission);
        }
        catch
        {
            // The ring may now be ahead of the publication, and the removal IDs of this step are lost.
            // The next writer turn publishes a reset, even when it has no work. Ring owners stop counting
            // as pending, so admission stays open and a new write can start that turn.
            _resetRequired = true;
            lock (_gate) foreach (var entry in _entries) _inFlight.Remove(entry.Owner);
            throw;
        }
    }

    private void ReleaseDiscardedAndStaleWork(LinkedList<Work> work, Queue<Work> discarded, long generation, List<ILogTextContent> released)
    {
        // Internal fault injection runs before any ownership transfer in this step.
        _writerStep?.Invoke(WriterStep.BeforeApply);
        // Each lease is registered for release before its work leaves, so a failure retries the work instead of losing it.
        while (discarded.TryPeek(out var item))
        {
            _lastSequence = Math.Max(_lastSequence, item.Id);
            released.Add(item.Write!.Owner.TakeInitialLease());
            discarded.Dequeue();
        }
        for (var node = work.First; node is not null;)
        {
            var next = node.Next;
            if (node.Value.Generation != generation)
            {
                if (node.Value.Write is { } stale)
                {
                    _lastSequence = Math.Max(_lastSequence, node.Value.Id);
                    released.Add(stale.Owner.TakeInitialLease());
                }
                work.Remove(node);
            }
            node = next;
        }
    }

    private void EvictOverCapacity(ref long retained, List<ILogTextContent> released, List<long> removed)
    {
        while (_entries.Count > _maxEntries || retained > _maxCharacters)
        {
            _writerStep?.Invoke(WriterStep.BeforeEviction);
            // The release is registered before the ring changes, so a failure cannot strand the ring lease.
            var evicted = _entries.Peek();
            released.Add(evicted.Entry.TextContent);
            _entries.Dequeue();
            retained -= evicted.Owner.ResidentCharacters;
            evicted.Group.Members.Dequeue();
            if (evicted.Group.Members.Count == 0)
            {
                var bucket = _groups[evicted.Group.Key];
                bucket.Remove(evicted.Group);
                if (bucket.Count == 0) _groups.Remove(evicted.Group.Key);
            }
            _evictedCount++;
            _writerStep?.Invoke(WriterStep.BeforeRemovalRecord);
            if (removed.Count <= _maxEntries) removed.Add(evicted.Entry.EntryId);
        }
    }

    private void Publish(List<long> removed, bool reset, long admission)
    {
        var version = _version + 1;
        var requiresReset = reset || _resetRequired || removed.Count > _maxEntries;
        var marker = new ChangeMarker(version, requiresReset, requiresReset ? [] : removed.ToImmutableArray());
        var history = _history.Append(marker).ToList();
        while (history.Count > _maxEntries || history.Sum(m => (long)m.Removed.Length) > _maxEntries) history.RemoveAt(0);
        var committed = history.ToImmutableArray();
        _history.EnsureCapacity(committed.Length);
        var state = CreatePublication(version, committed, admission);
        PublishedState? old = null;
        try
        {
            lock (_gate)
            {
                // Clear/Dispose may occur inside a content comparison. Discard this step; never retry it.
                if (!_disposed && _generation.IsCurrent(_writerGeneration))
                {
                    old = _published; _published = state;
                    _version = version; _resetRequired = false;
                    // The capacity is reserved above, so the history copy cannot fail after the swap.
                    _history.Clear();
                    foreach (var change in committed) _history.Enqueue(change);
                    foreach (var entry in _entries) _inFlight.Remove(entry.Owner);
                    while (_snapshotWaiters.First is { Value: var waiter } && waiter.Admission <= admission)
                    {
                        _snapshotWaiters.RemoveFirst();
                        state.Retain();
                        waiter.Completion.SetResult(state);
                    }
                }
            }
        }
        finally { (old ?? state).Release(); }
    }

    // A failure releases the leases taken so far, so the ring keeps the only reference to each entry.
    private PublishedState CreatePublication(long version, ImmutableArray<ChangeMarker> history, long admission)
    {
        var entries = ImmutableArray.CreateBuilder<PublishedEntry>(_entries.Count);
        ILogTextContent? lease = null;
        try
        {
            foreach (var e in _entries)
            {
                lease = e.Owner.Lease();
                entries.Add(new PublishedEntry(e.Entry with { TextContent = lease }, e.AddedVersion));
                lease = null;
            }
            _writerStep?.Invoke(WriterStep.AfterPublicationLeases);
            return new PublishedState(version, _writerGeneration, _lastSequence, _evictedCount, entries.ToImmutable(), history, admission);
        }
        catch
        {
            lease?.Dispose();
            foreach (var e in entries) e.Entry.TextContent.Dispose();
            throw;
        }
    }

    private bool Notify()
    {
        PublishedState state;
        EventHandler<LogChangeSet>? changed;
        lock (_gate)
        {
            // This attempt covers only published work. A wake for work still pending must
            // survive if the clock fails before that work reaches a later publication.
            if (_pending.Count == 0 && _discarded.Count == 0 && _cleanup.Count == 0)
                _notificationRequested = false;
            if (_disposed || !_ready || !_generation.IsCurrent(_published.Generation) || _published.Version == _notifiedVersion) return true;
            changed = _changed;
            if (changed is null) { _notifiedVersion = _published.Version; return true; }
            state = _published;
            state.Retain();
        }
        try
        {
            DateTimeOffset capturedAt;
            try { capturedAt = _clock.GetUtcNow().ToUniversalTime(); }
            catch (Exception exception)
            {
                // Leave the notification cursor unchanged until another explicit writer wake.
                TraceError("LogStore notification clock threw", exception);
                return false;
            }
            using var changes = state.Changes(_notifiedVersion, capturedAt);
            lock (_gate) _notifiedVersion = state.Version;
            foreach (EventHandler<LogChangeSet> callback in changed.GetInvocationList())
                RunCallback(() => { if (IsCurrent(changes.Generation)) callback(this, changes); });
            return true;
        }
        finally { state.Release(); }
    }

    private void DetachEntries(List<ILogTextContent> released)
    {
        // Reserved first, so registration cannot stop halfway and leave a released lease in the ring.
        released.EnsureCapacity(released.Count + _entries.Count);
        foreach (var entry in _entries) released.Add(entry.Entry.TextContent);
        _entries.Clear();
        _groups.Clear();
    }

    private static void RunCallback(Action callback)
    {
        try { callback(); }
        catch (Exception exception) { TraceError("LogStore app callback threw", exception); }
    }

    private void FaultSnapshotWaiters(Exception exception)
    {
        lock (_gate)
        {
            foreach (var waiter in _snapshotWaiters) waiter.Completion.TrySetException(exception);
            _snapshotWaiters.Clear();
        }
    }

    private static void TraceError(string message, Exception exception)
    {
        try { Trace.TraceError("{0}: {1}", message, exception); }
        catch { /* A diagnostic listener cannot prevent recovery or cleanup. */ }
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);

    private PreparedWrite Prepare(LogWrite write)
    {
        ArgumentNullException.ThrowIfNull(write);
        ArgumentNullException.ThrowIfNull(write.SourceId);
        ArgumentNullException.ThrowIfNull(write.TextContent);
        if (!Enum.IsDefined(write.Level)) throw new ArgumentOutOfRangeException(nameof(write), "Unknown log level.");
        var length = write.TextContent.Length;
        var resident = write.TextContent.ResidentCharacterCount;
        var textVersion = write.TextContent.Version;
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        ArgumentOutOfRangeException.ThrowIfNegative(resident);
        if (write.LinkSpans is { } spans) ConsoleLinkIndex.Validate(spans, length);
        var timestamp = (write.Timestamp ?? _clock.GetUtcNow()).ToUniversalTime();
        var key = new GroupKey(write.SourceId, write.Level, _fingerprint(write.TextContent));
        return new PreparedWrite(write, timestamp, key, new ContentOwner(write.TextContent, length, resident, textVersion, QueueCleanup));
    }

    // Writer steps where tests inject a failure. Each step precedes work that can throw, such as an allocation.
    internal enum WriterStep { BeforeApply, BeforeCommit, BeforeEviction, BeforeRemovalRecord, AfterPublicationLeases }

    private sealed record Work(long Generation, long Id, long Admission, PreparedWrite? Write);
    private sealed record SnapshotWaiter(long Admission, TaskCompletionSource<PublishedState> Completion);
    private readonly record struct GroupKey(string SourceId, LogLevel Level, ulong Hash);
    private sealed record PreparedWrite(LogWrite Write, DateTimeOffset Timestamp, GroupKey Key, ContentOwner Owner);
    private sealed record ChangeMarker(long Version, bool Reset, ImmutableArray<long> Removed);
    private sealed record PublishedEntry(LogEntry Entry, long AddedVersion);
    private sealed record StoredEntry(LogEntry Entry, long AddedVersion, Group Group, ContentOwner Owner);
    private sealed class Group(long id, GroupKey key)
    {
        internal long Id { get; } = id;
        internal GroupKey Key { get; } = key;
        internal Queue<StoredEntry> Members { get; } = new();
    }

    private sealed class PublishedState(long version, long generation, long lastSequence, long evictedCount,
        ImmutableArray<PublishedEntry> entries, ImmutableArray<ChangeMarker> history, long admission = 0)
    {
        // Interlocked pins this immutable publication. Acquiring it under _gate takes constant time.
        private int _references = 1;
        internal long Version => version;
        internal long Generation => generation;
        internal long Admission => admission;
        internal ImmutableDictionary<long, long> TextVersions { get; } = entries.ToImmutableDictionary(e => e.Entry.EntryId, e => e.Entry.TextContent.Version);
        internal void Retain() => Interlocked.Increment(ref _references);
        internal void Release()
        {
            if (Interlocked.Decrement(ref _references) == 0)
                foreach (var entry in entries) entry.Entry.TextContent.Dispose();
        }
        internal bool HasUnchangedRows(ConsoleProjection projection, ConsoleRow[] rows)
        {
            // The ring evicts only from the front. A new member changes a copied group's time and count.
            if (entries.IsEmpty || rows.Any(row => row.MemberSequences[0] < entries[0].Entry.Sequence)) return false;
            if (!projection.Deduplicate) return true;
            var groups = rows.Select(row => row.Id.Value).ToHashSet();
            for (var i = entries.Length - 1; i >= 0 && entries[i].Entry.Sequence > projection.LastSequence; i--)
                if (groups.Contains(entries[i].Entry.GroupId)) return false;
            return true;
        }
        internal LogSnapshot Capture(DateTimeOffset capturedAt) => new(version, generation, lastSequence, evictedCount, capturedAt,
            entries.Select(e => e.Entry with { TextContent = ContentOwner.Retain(e.Entry.TextContent) }).ToImmutableArray());
        internal LogChangeSet Changes(long fromVersion, DateTimeOffset capturedAt)
        {
            var snapshot = Capture(capturedAt);
            var reset = !history.IsEmpty && (fromVersion < history[0].Version - 1 || history.Any(m => m.Version > fromVersion && m.Reset));
            var ids = entries.Where(e => e.AddedVersion > fromVersion).Select(e => e.Entry.EntryId).ToHashSet();
            var added = reset ? snapshot.Entries : snapshot.Entries.Where(e => ids.Contains(e.EntryId)).ToImmutableArray();
            var removed = reset ? [] : history.Where(m => m.Version > fromVersion).SelectMany(m => m.Removed).Distinct().ToImmutableArray();
            return new LogChangeSet(fromVersion, snapshot, reset, added, removed);
        }
    }
}
