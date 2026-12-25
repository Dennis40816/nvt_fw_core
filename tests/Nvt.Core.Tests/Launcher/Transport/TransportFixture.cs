// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Diagnostics;
using System.IO.Pipes;
using Nvt.Core.Launcher.Contracts;
using Nvt.Core.Launcher.Setup;
using Nvt.Core.Launcher.Transport;
using Nvt.Core.Processes;
using Nvt.Core.TestSupport;
using Xunit;

namespace Nvt.Core.Tests.Launcher.Transport;

internal static class TransportFixture
{
    internal const int ApplicationReadyCharacters = 128;
    internal const int LauncherReadyCharacters = 4_096;
    internal const int BootstrapIdentityCharacters = 128;
    internal static readonly ImmutableBootstrapWaitBudget StartupBudget =
        ManagedLauncherEntryCoordinator.RemainingBudget(TimeSpan.Zero);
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

    internal static ManagedLauncherIdentity Launcher() =>
        ManagedLauncherIdentity.Create(Descriptor, 200_000_000, Version, "fixture-admission",
            new string('a', 64), Version, 1, Descriptor.LauncherExecutableRelativePath, 123,
            new string('b', 64));

    internal static async Task WaitForExitAsync(int processId)
    {
        try
        {
            using Process process = Process.GetProcessById(processId);
            await SignalWait.WaitAsync(process.WaitForExitAsync(TestContext.Current.CancellationToken),
                "READY probe exit", cancellationToken: TestContext.Current.CancellationToken);
        }
        catch (ArgumentException)
        {
            // The probe already exited before the process handle was opened.
        }
    }
}

/// <summary>Holds EOF on a complete, unterminated READY line until the adapter observes exit.</summary>
internal sealed class PendingReadyPipe(string handleName, string marker) : IDisposable
{
    private readonly ProtocolEnvironmentScope _environment = new(
        ("CORE_TEST_PROBE_PROCESS_MARKER", marker), ("CORE_TEST_PROBE_PARTIAL_DROP", "0"));

    // The start worker owns the duplicate until it yields. The test disposes it after the start finishes.
    private AnonymousPipeClientStream? _writer;

    internal ManagedProcessStartHooks Hooks => new(HoldWriter, WaitForProbeExit);

    private void HoldWriter(ProcessStartInfo info)
    {
        IntPtr handle = ProcessInheritedHandle.Parse(handleName, info.Environment[handleName]!).Handle;
        _writer = new AnonymousPipeClientStream(PipeDirection.Out, WindowsPipeHandles.Duplicate(handle));
    }

    private void WaitForProbeExit()
    {
        int pid = TaskBlock.UntilComplete(ProcessMarkerWaiter.WaitAsync(marker, TestContext.Current.CancellationToken));
        TaskBlock.UntilComplete(TransportFixture.WaitForExitAsync(pid));

        // Exit is now synchronous. Release EOF when the start worker yields on the pending read or
        // returns its result. Reader continuations on other threads must not release the writer.
        var worker = new AsyncLocal<int>(change =>
        {
            if (change.PreviousValue == Environment.CurrentManagedThreadId)
            {
                _writer!.Dispose();
            }
        });
        worker.Value = Environment.CurrentManagedThreadId;
    }

    public void Dispose()
    {
        _writer?.Dispose();
        _environment.Dispose();
    }
}
