// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.RuntimeQuery;

namespace Nvt.Core.Avalonia.RuntimeQuery;

/// <summary>Starts and stops a caller-created runtime query server.</summary>
public sealed class RuntimeQueryHost
{
    private readonly Func<RuntimeQueryIpcServer> _factory;
    private readonly Lock _sync = new();
    private RuntimeQueryIpcServer? _server;
    // The last stop, shared with later callers until a new server starts. Guarded by _sync.
    private Task _stopTask = Task.CompletedTask;

    /// <summary>Creates a host that obtains a new server for each start after a stop.</summary>
    /// <param name="factory">Creates a server with the tool's handler and configuration.</param>
    public RuntimeQueryHost(Func<RuntimeQueryIpcServer> factory)
    {
        ArgumentNullException.ThrowIfNull(factory);
        _factory = factory;
    }

    /// <summary>
    /// Creates one server under a lock, or does nothing when one is already present. It starts at once, or after a
    /// stop that is still running: that server holds the pipe until then.
    /// </summary>
    public void Start()
    {
        lock (_sync)
        {
            if (_server is not null)
            {
                return;
            }

            var server = _factory();
            _server = server;
            if (_stopTask.IsCompleted)
            {
                server.Start();
            }
            else
            {
                _ = _stopTask.ContinueWith(
                    _ => StartIfStillCurrent(server),
                    CancellationToken.None,
                    TaskContinuationOptions.None,
                    TaskScheduler.Default);
            }
        }
    }

    private void StartIfStillCurrent(RuntimeQueryIpcServer server)
    {
        lock (_sync)
        {
            // A later stop has already disposed this server.
            if (ReferenceEquals(_server, server))
            {
                server.Start();
            }
        }
    }

    /// <summary>Removes the current server under a lock and disposes it. Later calls return the same stop until the next start.</summary>
    public Task StopAsync()
    {
        lock (_sync)
        {
            if (_server is { } server)
            {
                _server = null;
                var disposal = server.DisposeAsync().AsTask();
                // A server that was still waiting to start must not hide the stop it was waiting for.
                _stopTask = _stopTask.IsCompleted ? disposal : Task.WhenAll(_stopTask, disposal);
            }

            return _stopTask;
        }
    }
}
