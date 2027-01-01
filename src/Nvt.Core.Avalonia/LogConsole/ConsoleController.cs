// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using System.ComponentModel;
using System.Runtime.ExceptionServices;
using System.Windows.Input;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.Input;
using Nvt.Core.Avalonia.Threading;
using Nvt.Core.LogConsole;

namespace Nvt.Core.Avalonia.LogConsole;

/// <summary>Owns console inputs and leased projections on the registered Core UI thread.</summary>
/// <remarks>Create, invoke intents, and dispose on the UI thread. The app owns the store.
/// Consumers borrow Projection until replacement; bindings receive the replacement before old leases retire.
/// Hosted controls suspend store observation when the last view detaches and resume it on attachment.</remarks>
public sealed class ConsoleController : INotifyPropertyChanged, IDisposable
{
    private readonly LogStore _store;
    private readonly Dispatcher _dispatcher;
    // _workGate protects notification scheduling, disposal, and the single pending operation.
    private readonly Lock _workGate = new();
    private DispatcherOperation? _pending;
    internal int PendingOperationCount { get { lock (_workGate) return _pending is null ? 0 : 1; } }
    private bool IsDetached { get { lock (_workGate) return _attachments is { Count: 0 }; } }
    // _workGate protects view tokens, which never reference a view. Null is standalone; empty is detached.
    private HashSet<IDisposable>? _attachments;
    private bool _refreshRequested;
    private bool _refreshRetryAvailable;
    private bool _disposed;
    // _workGate records locked lifecycle queries; diagnostics read the counter with Volatile.
    private int _lifecycleLockReads;
    internal int LifecycleLockReads => Volatile.Read(ref _lifecycleLockReads);
    // _workGate protects the one command state version, including cross-thread store notifications.
    private long _stateVersion;
    // Notifications and display refreshes affect availability, but do not change the user's inputs.
    private long _storeChanges;
    internal long CommandStateVersion => ReadLifecycle().Version;
    // All presentation fields and retired leases are UI-thread-only.
    private int _commandProjectionCaptures;
    internal int CommandProjectionCaptures => _commandProjectionCaptures;
    private ConsoleFilter _filter = new();
    private ConsoleViewState _viewState = new();
    private ProjectionLease _current = null!;
    private ConsoleProjection _projection => _current.Projection;
    private ProjectionLease? _retired;
    private ConsoleLinkCache? _linkCache = new(maxEntries: 512, maxSpans: 4096, maxTargetCharacters: 131072);
    internal object? LinkCacheIdentity => _linkCache;
    private ConsoleExportOptions _exportOptions = new();
    private Exception? _refreshError;
    // UI-thread-only nesting; Dispose defers lease release until all active callbacks return.
    private int _notificationDepth;

    /// <summary>Subscribes before startup capture and enables notifications; does not take store ownership.</summary>
    public ConsoleController(LogStore store, ImmutableArray<ConsoleSource> sources,
        ConsoleProjectionOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(store);
        if (!UiThread.IsCurrent(out var dispatcher, out _))
            throw new InvalidOperationException("Create the console on the registered Core UI thread.");
        _dispatcher = dispatcher!;
        _store = store;
        ValidateSources(sources, options);
        Options = (options ?? new()) with { SourceRegistry = sources };
        ArgumentNullException.ThrowIfNull(Options.RelativeTimeTemplate);
        ArgumentNullException.ThrowIfNull(Options.Culture);
        try
        {
            _ = ConsoleTimeFormatter.Format(default, default, ConsoleTimeMode.Relative,
                Options.RelativeTimeTemplate, Options.Culture);
        }
        catch (FormatException error)
        {
            throw new ArgumentException("RelativeTimeTemplate must be a valid composite format with placeholder 0.", nameof(options), error);
        }
        ToggleLevelCommand = Command<LogLevel>(level =>
        {
            if (!Enum.IsDefined(level)) throw new ArgumentOutOfRangeException(nameof(level));
            var removed = _filter.EnabledLevels.Remove(level);
            SetFilter(_filter with
            {
                EnabledLevels = ReferenceEquals(removed, _filter.EnabledLevels)
                ? _filter.EnabledLevels.Add(level) : removed
            });
        });
        ToggleOnlyMatchesCommand = Command(() => SetFilter(_filter with { OnlyMatches = !_filter.OnlyMatches }));
        ToggleDedupeCommand = Command(() => SetFilter(_filter with { Deduplicate = !_filter.Deduplicate }));
        SetTimeModeCommand = Command<ConsoleTimeMode>(mode =>
        {
            if (!Enum.IsDefined(mode)) throw new ArgumentOutOfRangeException(nameof(mode));
            SetFilter(_filter with { TimeMode = mode });
        });
        ClearCommand = Command(() => { InvalidateCommandState(); _store.Clear(); });
        ResetFiltersCommand = Command(() => SetFilter(new ConsoleFilter { TimeMode = _filter.TimeMode }));
        ToggleExportTimeCommand = Command(() => SetExportOptions(_exportOptions with { IncludeTime = !_exportOptions.IncludeTime }));
        ToggleExportLevelCommand = Command(() => SetExportOptions(_exportOptions with { IncludeLevel = !_exportOptions.IncludeLevel }));
        RowCommands = new(this, notifications => PublishNotifications(notifications));
        _store.Changed += StoreChanged;
        try
        {
            LogSnapshot? snapshot = _store.CaptureSnapshot();
            try
            {
                _current = new(ConsoleProjector.Project(snapshot, _filter, _viewState, Options), snapshot);
                _linkCache.Synchronize(snapshot);
                snapshot = null; // Ownership moved into the paired lease.
            }
            finally { snapshot?.Dispose(); }
            _store.SetReady(true);
        }
        catch
        {
            _store.Changed -= StoreChanged;
            DispatcherOperation? pending;
            lock (_workGate) { Volatile.Write(ref _disposed, true); pending = _pending; _pending = null; }
            pending?.Abort();
            _current?.Dispose();
            throw;
        }
    }

    /// <summary>Publishes input and projection replacements on the UI thread.</summary>
    public event PropertyChangedEventHandler? PropertyChanged;
    /// <summary>Gets the current immutable filter. Time mode lives here, as in the data contract.</summary>
    public ConsoleFilter Filter => _filter;
    /// <summary>Gets the current immutable reading, expansion, and selection state.</summary>
    public ConsoleViewState ViewState => _viewState;
    /// <summary>Gets injected source, template, culture, and zone inputs.</summary>
    public ConsoleProjectionOptions Options { get; }
    /// <summary>Gets the current borrowed projection; consumers must not dispose it.</summary>
    public ConsoleProjection Projection => _projection;
    /// <summary>Gets the independent export flags used by app adapters.</summary>
    public ConsoleExportOptions ExportOptions => _exportOptions;
    /// <summary>Gets the app-owned, nonblocking link adapter. Configure before binding the list.</summary>
    public IConsoleLinkOpener? LinkOpener { get; init; }
    /// <summary>Gets the app-owned, nonblocking clipboard adapter. Configure before binding the list.</summary>
    public IConsoleClipboard? Clipboard { get; init; }
    /// <summary>Copies visible selected rows through Clipboard, bounded to 65,536 UTF-16 characters.</summary>
    public ICommand CopySelectionCommand => RowCommands.CopySelection;
    internal ConsoleRowCommands RowCommands { get; }
    /// <summary>Gets the most recent refresh failure; the next successful refresh clears it.</summary>
    public Exception? RefreshError => _refreshError;
    /// <summary>Toggles one level, including levels with zero events.</summary>
    public ICommand ToggleLevelCommand { get; }
    /// <summary>Toggles search filtering while preserving highlights.</summary>
    public ICommand ToggleOnlyMatchesCommand { get; }
    /// <summary>Toggles grouping of duplicate events.</summary>
    public ICommand ToggleDedupeCommand { get; }
    /// <summary>Selects an Absolute, Relative, or Hidden time mode.</summary>
    public ICommand SetTimeModeCommand { get; }
    /// <summary>Clears the app-owned store through its generation fence.</summary>
    public ICommand ClearCommand { get; }
    /// <summary>Resets filtering and dedupe, retaining time presentation and reading state.</summary>
    public ICommand ResetFiltersCommand { get; }
    /// <summary>Toggles inclusion of the time in export. Export writes it in the time zone of the system.</summary>
    public ICommand ToggleExportTimeCommand { get; }
    /// <summary>Toggles inclusion of levels in export.</summary>
    public ICommand ToggleExportLevelCommand { get; }

    /// <summary>Selects ordinal source IDs. An empty set selects all sources.</summary>
    public void SetSelectedSources(IEnumerable<string> sources)
    {
        VerifyActive();
        ArgumentNullException.ThrowIfNull(sources);
        SetFilter(_filter with { SelectedSources = sources.ToImmutableHashSet(StringComparer.Ordinal) });
    }

    /// <summary>Sets the literal query; whitespace alone clears the search condition.</summary>
    public void SetSearchText(string? text)
    {
        VerifyActive();
        SetFilter(_filter with { SearchText = string.IsNullOrWhiteSpace(text) ? string.Empty : text });
    }

    /// <summary>Accepts immutable intents from the list. The list never writes controller state directly.</summary>
    public void RequestViewState(ConsoleViewState state)
    {
        VerifyActive();
        ArgumentNullException.ThrowIfNull(state);
        if (_viewState == state) return;
        // The list stamps a new pause with the capture time of what it shows, which is old after an idle interval.
        if (_viewState.Follow is ConsoleFollow.Following && state.Follow is ConsoleFollow.Paused paused
            && paused.PausedAt == _projection.CapturedAt)
        {
            try
            {
                using var snapshot = _store.CaptureSnapshot();
                state = state with { Follow = new ConsoleFollow.Paused(paused.Anchor, snapshot.CapturedAt) };
            }
            // The app may dispose its store first; the page keeps the last content and can still be scrolled.
            catch (ObjectDisposedException error) when (error.ObjectName == typeof(LogStore).FullName) { }
        }
        var selectionChanged = !ReferenceEquals(_viewState.Selection, state.Selection);
        var positionOnly = !selectionChanged && _viewState.ExpandedIds == state.ExpandedIds && _viewState.IsExpanded == state.IsExpanded
            && _viewState.Follow is ConsoleFollow.Paused before && state.Follow is ConsoleFollow.Paused after
            && before.PausedAt == after.PausedAt && before.Anchor.Generation == after.Anchor.Generation
            && before.Anchor.ThroughSequence == after.Anchor.ThroughSequence && before.Anchor.RowOrder == after.Anchor.RowOrder;
        _viewState = state;
        InvalidateCommandState();
        // Moving within a pause leaves the rows intact. Any pending refresh will use the new anchor.
        if (!positionOnly) Schedule(true);
        Notify(nameof(ViewState));
        if (selectionChanged) ((IRelayCommand)CopySelectionCommand).NotifyCanExecuteChanged();
    }

    /// <summary>Captures a pause at the current projection without changing selection or expansion.</summary>
    public void Pause(ConsoleRowId? rowId = null, int textOffset = 0, double pixelOffset = 0)
    {
        VerifyActive();
        using var snapshot = _store.CaptureSnapshot();
        RequestViewState(_viewState.Pause(_projection, rowId, textOffset, pixelOffset, snapshot.CapturedAt));
    }

    /// <summary>Resumes following; this is the controller intent for jump to latest.</summary>
    public void Resume()
    {
        VerifyActive();
        RequestViewState(_viewState.Resume());
    }

    internal void FilterByLevel(LogLevel level) => SetFilter(_filter with { EnabledLevels = [level] });

    private static void ValidateSources(ImmutableArray<ConsoleSource> sources, ConsoleProjectionOptions? options)
    {
        if (sources.IsDefault) throw new ArgumentException("Sources must be initialized.", nameof(sources));
        if (options is { SourceRegistry.IsDefault: true }) throw new ArgumentException("SourceRegistry must be initialized.", nameof(options));
        if (options is { SourceRegistry.IsEmpty: false } && !sources.SequenceEqual(options.SourceRegistry))
            throw new ArgumentException("Sources and SourceRegistry must agree when both are supplied.", nameof(options));
    }

    // After Dispose the cache is gone. A view that is still attached falls back to the spans the row carries.
    internal ConsoleLinkIndex GetLinks(ConsoleRow row)
        => _linkCache?.GetLinks(_current.Snapshot, row) ?? UncachedLinks(row);

    internal ConsoleLinkIndex GetCommandLinks(ConsoleRow row)
    {
        if (_linkCache is not { } cache) return UncachedLinks(row);
        using var snapshot = CaptureCommandSnapshot();
        return snapshot is null ? UncachedLinks(row) : cache.GetLinks(snapshot, row);
    }

    private static ConsoleLinkIndex UncachedLinks(ConsoleRow row) => new(row.LinkSpans ?? [], row.TextContent.Length);

    // Availability gate for commands: no snapshot and no projection. It is false after Dispose, after Clear advanced
    // the admission generation of the published projection, and after the app-owned store shut down.
    internal bool IsPublishedStateCurrent
    {
        get
        {
            _dispatcher.VerifyAccess();
            if (!IsActive) return false;
            try { return _store.IsCurrent(_projection.Generation); }
            catch (ObjectDisposedException error) when (error.ObjectName == typeof(LogStore).FullName) { return false; }
        }
    }

    internal ConsoleProjection? CaptureCommandProjection()
    {
        _dispatcher.VerifyAccess();
        var lifecycle = ReadLifecycle();
        if (!lifecycle.Active) return null;
        _commandProjectionCaptures++;
        using var snapshot = CaptureCommandSnapshot();
        if (snapshot is null) return null;
        var projection = ConsoleProjector.Project(snapshot, _filter, _viewState, Options, _current.Search, null);
        if (InputVersion == lifecycle.Inputs && _store.IsCurrent(projection.Generation)) return projection;
        projection.Dispose();
        return null;
    }

    private LogSnapshot? CaptureCommandSnapshot()
    {
        try { return _store.CaptureSnapshot(); }
        catch (ObjectDisposedException error) when (error.ObjectName == typeof(LogStore).FullName) { return null; }
    }

    internal bool IsCommandStateCurrent(long version, ConsoleProjection projection)
    {
        var lifecycle = ReadLifecycle();
        // A link's representative and structured targets can change before Changed reaches us.
        return lifecycle.Active && lifecycle.Version == version && _store.IsCurrent(projection);
    }

    internal bool IsCopyCurrent(long inputs, ConsoleProjection projection, ConsoleRow[] rows)
        => InputVersion == inputs && _store.IsCopyCurrent(projection, rows);

    private void InvalidateCommandState() { lock (_workGate) _stateVersion++; }
    private void InvalidatePublishedState() { lock (_workGate) { _stateVersion++; _storeChanges++; } }
    internal long InputVersion => ReadLifecycle().Inputs;

    private sealed record ProjectionLease(ConsoleProjection Projection, LogSnapshot Snapshot,
        ConsoleProjector.SearchResults? Search = null) : IDisposable
    {
        public void Dispose() { Projection.Dispose(); Snapshot.Dispose(); }
    }

    private RelayCommand Command(Action execute) => new(() => { VerifyActive(); execute(); }, () => IsActive);
    private RelayCommand<T> Command<T>(Action<T> execute) where T : struct
        => new(value => { VerifyActive(); execute(value); }, _ => IsActive);
    // The controller accepts commands until Dispose. The lock publishes the flag to every thread that asks.
    internal bool IsActive => ReadLifecycle().Active;
    private (bool Active, long Version, long Inputs) ReadLifecycle()
    {
        lock (_workGate)
        {
            _lifecycleLockReads++;
            return (!_disposed, _stateVersion, _stateVersion - _storeChanges);
        }
    }
    // The same disposal flag is published for automation reads without acquiring the scheduling gate.
    internal bool AutomationActive => !Volatile.Read(ref _disposed);
    private void VerifyActive()
    {
        _dispatcher.VerifyAccess();
        ObjectDisposedException.ThrowIf(!IsActive, this);
    }
    private void SetFilter(ConsoleFilter filter)
    {
        if (_filter == filter) return;
        _filter = filter;
        InvalidateCommandState();
        Schedule(true);
        Notify(nameof(Filter));
    }
    private void SetExportOptions(ConsoleExportOptions options)
    {
        _exportOptions = options;
        InvalidateCommandState();
        Notify(nameof(ExportOptions));
    }
    private void StoreChanged(object? sender, LogChangeSet changes)
    {
        InvalidatePublishedState();
        Schedule(true);
    }
    private void Schedule(bool refresh, bool retry = false)
    {
        lock (_workGate)
        {
            if (_disposed || _attachments is { Count: 0 } || retry && !_refreshRetryAvailable) return;
            if (refresh)
            {
                _refreshRequested = true;
                // One automatic retry per explicit refresh request; cleanup posts cannot replenish it.
                _refreshRetryAvailable = !retry;
            }
            _pending ??= _dispatcher.InvokeAsync(Drain, DispatcherPriority.Background);
        }
    }
    private void Drain()
    {
        bool refresh;
        lock (_workGate)
        {
            _pending = null;
            if (_disposed || _attachments is { Count: 0 }) return;
            // A subscriber may pump the dispatcher. Keep its borrowed leases pinned.
            if (_notificationDepth != 0) return;
            refresh = _refreshRequested;
            _refreshRequested = false;
        }
        // Background priority lets binding/layout/render work consume the replacement first.
        ReleaseRetiredProjection();
        if (!refresh) return;
        List<Exception> notificationErrors = [];
        if (!TryRefresh(notificationErrors)) return;
        var errorChanged = SetRefreshError(null);
        ((ConsoleCopySelectionCommand)CopySelectionCommand).Notify(notifications => PublishNotifications(notifications, notificationErrors));
        Notify(nameof(ViewState), notificationErrors);
        Notify(nameof(Projection), notificationErrors);
        if (errorChanged) Notify(nameof(RefreshError), notificationErrors);
        Schedule(false);
        RethrowNotificationErrors(notificationErrors);
    }
    private bool TryRefresh(List<Exception> notificationErrors)
    {
        ConsoleProjection? next = null;
        LogSnapshot? snapshot = null;
        try
        {
            var inputs = InputVersion;
            var previous = _current;
            snapshot = _store.CaptureSnapshot();
            var search = _filter.SearchText.Length == 0 ? null : new ConsoleProjector.SearchResults(_filter.SearchText);
            next = ConsoleProjector.Project(snapshot, _filter, _viewState, Options, previous.Search, search);
            // Allow new entries, but never replace a newer projection adopted by a nested dispatcher run.
            if (InputVersion != inputs || !ReferenceEquals(previous, _current))
            {
                Schedule(true, retry: true);
                return false;
            }
            var remapped = _viewState.Remap(_projection, next);
            if (_viewState.Follow is ConsoleFollow.Paused && _projection.Deduplicate != next.Deduplicate)
                next = ConsoleProjectionTransfer.WithPausedOrder(next, remapped);
            // Clear advances admission generation before the writer publishes its reset.
            if (!IsActive || !_store.IsCurrent(snapshot.Generation)) return false;
            _linkCache!.Synchronize(snapshot);
            _retired = _current;
            _current = new(next, snapshot, search);
            next = null;
            snapshot = null; // Adopt the producing snapshot and projection atomically.
            _viewState = remapped;
            InvalidatePublishedState();
            return true;
        }
        // A reader supplied by the host can throw any non-fatal type. Keep the last good projection, report the
        // failure through RefreshError and recover on the next change. Fatal runtime failures are not swallowed.
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            if (SetRefreshError(error)) Notify(nameof(RefreshError), notificationErrors);
            Schedule(false);
            RethrowNotificationErrors(notificationErrors);
            return false;
        }
        finally { next?.Dispose(); snapshot?.Dispose(); }
    }
    private void RethrowNotificationErrors(List<Exception> errors)
    {
        if (errors.Count == 0) return;
        var failure = ExceptionDispatchInfo.Capture(errors.Count == 1 ? errors[0] : new AggregateException(errors));
        // InvokeAsync stores exceptions in its task; Post enters the dispatcher's unhandled path.
        _dispatcher.Post(failure.Throw);
    }
    private bool SetRefreshError(Exception? error)
    {
        if (ReferenceEquals(_refreshError, error)) return false;
        _refreshError = error;
        return true;
    }
    private void Notify(string name, List<Exception>? notificationErrors = null)
    {
        if (!IsActive) return;
        var args = new PropertyChangedEventArgs(name);
        PublishNotifications((PropertyChanged?.GetInvocationList().Cast<PropertyChangedEventHandler>() ?? [])
            .Select(handler => (Action)(() => handler(this, args))), notificationErrors, () => IsActive, notificationErrors is not null);
    }

    private void PublishNotifications(IEnumerable<Action> notifications, List<Exception>? notificationErrors = null,
        Func<bool>? continuePublishing = null, bool isolateErrors = true)
    {
        var errors = notificationErrors ?? [];
        _notificationDepth++;
        try
        {
            foreach (var notification in notifications)
            {
                if (continuePublishing?.Invoke() == false) break;
                try { notification(); }
                catch (Exception error) when (isolateErrors && error is not OutOfMemoryException)
                {
                    // Finish independent observers, then report every non-fatal failure through the dispatcher.
                    errors.Add(error);
                }
            }
        }
        finally
        {
            if (--_notificationDepth == 0)
            {
                if (IsActive)
                {
                    Schedule(false);
                    if (IsDetached) ReleaseRetiredProjection();
                }
                else ReleaseProjections();
            }
        }
        if (notificationErrors is null) RethrowNotificationErrors(errors);
    }

    private void ReleaseProjections()
    {
        ReleaseRetiredProjection();
        _current.Dispose();
    }

    private void ReleaseRetiredProjection() { _retired?.Dispose(); _retired = null; }

    internal IDisposable? AttachView()
    {
        _dispatcher.VerifyAccess();
        ViewAttachment? attachment = null;
        try
        {
            bool subscribe;
            bool refresh;
            lock (_workGate)
            {
                if (_disposed) return null;
                subscribe = _attachments is { Count: 0 };
                refresh = _attachments is null || subscribe;
                attachment = new(this);
                (_attachments ??= []).Add(attachment);
            }
            if (subscribe)
            {
                try { _store.Changed += StoreChanged; }
                // The app disposed the store before the page: stay detached; the finally releases the token.
                catch (ObjectDisposedException error) when (error.ObjectName == typeof(LogStore).FullName) { return null; }
            }
            if (refresh) Schedule(true);
            var owned = attachment;
            attachment = null;
            return owned;
        }
        finally { attachment?.Dispose(); }
    }

    private void DetachView(IDisposable attachment)
    {
        _dispatcher.VerifyAccess();
        DispatcherOperation? pending;
        lock (_workGate)
        {
            if (_attachments?.Remove(attachment) != true || _attachments.Count != 0 || _disposed) return;
            _stateVersion++;
            pending = _pending;
            _pending = null;
            _refreshRequested = false;
            _refreshRetryAvailable = false;
        }
        _store.Changed -= StoreChanged;
        pending?.Abort();
        if (_notificationDepth == 0) ReleaseRetiredProjection();
    }

    private sealed class ViewAttachment : IDisposable
    {
        // UI thread only; the token owns a controller reference and never a view reference.
        private ConsoleController? _owner;
        internal ViewAttachment(ConsoleController owner) => _owner = owner;
        public void Dispose()
        {
            var owner = _owner;
            _owner = null;
            owner?.DetachView(this);
        }
    }

    /// <summary>Unsubscribes, aborts queued work, and releases both owned projections. Safe to repeat.</summary>
    public void Dispose()
    {
        _dispatcher.VerifyAccess();
        DispatcherOperation? pending;
        bool unsubscribe;
        lock (_workGate)
        {
            if (_disposed) return;
            unsubscribe = _attachments is not { Count: 0 };
            Volatile.Write(ref _disposed, true);
            _attachments?.Clear();
            _stateVersion++;
            pending = _pending;
            _pending = null;
            _refreshRequested = false;
        }
        if (unsubscribe) _store.Changed -= StoreChanged;
        pending?.Abort();
        _linkCache = null;
        RowCommands.Release();
        if (_notificationDepth == 0) ReleaseProjections();
        foreach (var command in new[] { ToggleLevelCommand, ToggleOnlyMatchesCommand, ToggleDedupeCommand,
            SetTimeModeCommand, ClearCommand, ResetFiltersCommand, ToggleExportTimeCommand, ToggleExportLevelCommand, CopySelectionCommand })
            ((IRelayCommand)command).NotifyCanExecuteChanged();
    }
}
