// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Launcher.Contracts;
using Nvt.Core.Launcher.Transport;
using Nvt.Core.TestSupport;
using Xunit;

namespace Nvt.Core.Tests.Launcher.Transport;

internal static class TransportFixture
{
    internal const int ApplicationReadyCharacters = 128;
    internal const int LauncherReadyCharacters = 4_096;
    internal const int BootstrapIdentityCharacters = 128;
    internal static readonly ManagedAppVersion Version = ManagedAppVersion.Parse("1.2.3");
    internal static LauncherProtocolNames Names { get; } = new(
        "CORE_TEST_APP_READY_HANDLE", "CORE_TEST_APP_EXPECTED_VERSION",
        "CORE_TEST_LAUNCHER_READY_HANDLE", "CORE_TEST_LAUNCHER_EXPECTED_READY",
        "CORE_TEST_BOOTSTRAP_ADMISSION_HANDLE", "CORE_TEST_BOOTSTRAP_START_CONTEXT",
        "CORE_TEST_BOOTSTRAP_START_HANDLE", "CORE_TEST_LIFETIME_CONTEXT",
        "CORE_TEST_LIFETIME_HANDLE", "CORE_TEST_LIFETIME_JOB",
        "CORE_TEST_LIFETIME_STATE_PATH", "CORE_TEST_LIFETIME_KIND", "CORE_TEST_BOOTSTRAP_IDENTITY");

    internal static ProductDescriptor Descriptor { get; } = CreateDescriptor();

    internal static ProductDescriptor CreateDescriptor(string bootstrapFileName = "Fixture.Bootstrap.exe") =>
        new("Fixture", "test-runtime", "test-registry", "Fixture.exe", "launcher/Fixture.Launcher.exe",
            bootstrapFileName, static version => $"Fixture-v{version}-test-runtime", Names);

    internal static async Task AssertCancelledAsync(Task task)
    {
        // Observe the worker on the default scheduler without joining its synchronization context.
        Task completed = task.ContinueWith(
            static finished => { _ = finished.Exception; },
            CancellationToken.None,
            TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
        await SignalWait.WaitAsync(completed, "cancelled managed start",
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(task.IsCanceled, "The managed start must preserve caller cancellation.");
    }

    internal static async Task WaitForStartCleanupAsync(Task start, ManualTimeProvider time)
    {
        Task pending = time.WhenPendingAsync(1, 2 * ManagedProcessTermination.DefaultWaitTimeout,
            TestContext.Current.CancellationToken);
        await SignalWait.WaitAsync(pending, "managed start cleanup timer",
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.False(start.IsCompleted);
    }

    internal sealed record ExecutableLease(string ExecutablePath, string WorkingDirectory, bool IsValidForStart = true)
        : IManagedExecutableLaunchLease
    {
        public bool TryValidateForStart() => IsValidForStart;
        public void Dispose() { }
    }

    internal static ManagedLauncherIdentity Launcher() =>
        ManagedLauncherIdentity.Create(Descriptor, 200_000_000, Version, "fixture-admission",
            new string('a', 64), Version, 1, Descriptor.LauncherExecutableRelativePath, 123,
            new string('b', 64));
}
