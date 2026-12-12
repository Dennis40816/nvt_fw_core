// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Launcher.Contracts;
using Nvt.Core.Launcher.Persistence;
using Nvt.Core.TestSupport;

namespace Nvt.Core.Tests.Launcher.Coordination;

internal static class CoordinationFixture
{
    internal static readonly ProductDescriptor Product = new(
        "Synthetic App", "win-x64", "synthetic.registry", "SyntheticApp.exe",
        "launcher/SyntheticApp.Launcher.exe", "SyntheticApp.Bootstrap.exe",
        version => $"SyntheticApp-{version}",
        new("APP_READY", "APP_VERSION", "LAUNCHER_READY", "LAUNCHER_VERSION", "ADMISSION",
            "START_CONTEXT", "START_HANDLE", "LIFETIME_CONTEXT", "LIFETIME_HANDLE", "JOB", "STATE_PATH", "KIND", "BOOTSTRAP"));
}

// These disposables characterize the state-port contract only. Physical capability tests use L04 directly.
internal static class VersionManagerWriteLeaseTestSupport
{
    internal static WriteLeaseOperations ContendedFor(ManualTimeProvider time, TimeSpan duration)
    {
        long started = time.GetTimestamp();
        return new(
            path => time.GetElapsedTime(started) < duration
                ? throw new IOException("Writer sharing violation.", 32)
                : WriteLeaseOperations.Default.Open(path),
            () => time.GetTimestamp() / TimeSpan.TicksPerMillisecond,
            (delay, _) =>
            {
                time.Advance(delay);
                return Task.CompletedTask;
            });
    }

    internal static VersionManagerWriteLeaseResult Acquired()
    {
        NoOpLease? lease = new();
        try
        {
            var acquired = new VersionManagerWriteLeaseResult(VersionManagerWriteLeaseIssue.None, lease);
            lease = null; // The result owns the handle.
            return acquired;
        }
        finally { lease?.Dispose(); }
    }
    internal static VersionManagerWriteLeaseResult Busy() => new(VersionManagerWriteLeaseIssue.Busy);
    private sealed class NoOpLease : IDisposable
    {
        public void Dispose() { }
    }
}
