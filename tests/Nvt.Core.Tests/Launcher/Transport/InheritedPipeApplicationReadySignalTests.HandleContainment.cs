// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.IO.Pipes;
using Nvt.Core.Hosting;
using Nvt.Core.Launcher.Contracts;
using Nvt.Core.Launcher.Coordination;
using Nvt.Core.Launcher.Transport;
using Xunit;

namespace Nvt.Core.Tests.Launcher.Transport;

/// <summary>Verifies native inheritance clearing and invalid-context handle closure.</summary>
public sealed partial class InheritedPipeApplicationReadySignalTests
{
    /// <summary>A real READY handle is closed when its expected version is missing or blank.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task ApplicationReadyCaptureClosesHandleWhenExpectedVersionIsInvalid(
        string? expectedVersion)
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("This test requires Windows anonymous handle capture.");
        }
        using var pipe = new AnonymousPipeServerStream(
            PipeDirection.In,
            HandleInheritability.Inheritable);
        string inheritedDuplicate = WindowsPipeHandles.DuplicateClient(pipe);
        string? priorHandle = HostEnvironment.GetVariable(
            TransportFixture.Names.ApplicationReadyHandle);
        string? priorVersion = HostEnvironment.GetVariable(
            TransportFixture.Names.ExpectedApplicationVersion);
        try
        {
            Environment.SetEnvironmentVariable(
                TransportFixture.Names.ApplicationReadyHandle,
                inheritedDuplicate);
            Environment.SetEnvironmentVariable(
                TransportFixture.Names.ExpectedApplicationVersion,
                expectedVersion);

            using var signal = new InheritedPipeApplicationReadySignal(TransportFixture.Names);
            ApplicationReadySignalOutcome outcome = await signal.ReportReadyAsync(
                ManagedAppVersion.Parse("1.2.3"),
                TestContext.Current.CancellationToken);
            pipe.DisposeLocalCopyOfClientHandle();
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(
                TestContext.Current.CancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(2));
            using var reader = new StreamReader(pipe);

            Assert.Equal(ApplicationReadySignalOutcome.InvalidInheritedContext, outcome);
            Assert.Empty(await reader.ReadToEndAsync(timeout.Token));
            Assert.Null(HostEnvironment.GetVariable(
                TransportFixture.Names.ApplicationReadyHandle));
            Assert.Null(HostEnvironment.GetVariable(
                TransportFixture.Names.ExpectedApplicationVersion));
        }
        finally
        {
            Environment.SetEnvironmentVariable(
                TransportFixture.Names.ApplicationReadyHandle,
                priorHandle);
            Environment.SetEnvironmentVariable(
                TransportFixture.Names.ExpectedApplicationVersion,
                priorVersion);
        }
    }

    /// <summary>Desktop capture clears inheritance before any later child can start.</summary>
    [Fact]
    public async Task ApplicationReadyHandleIsNonInheritableImmediatelyAfterCapture()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("This test requires Windows anonymous handle capture.");
        }
        using var pipe = new AnonymousPipeServerStream(
            PipeDirection.In,
            HandleInheritability.Inheritable);
        string handle = WindowsPipeHandles.DuplicateClient(pipe);
        string? priorHandle = HostEnvironment.GetVariable(
            TransportFixture.Names.ApplicationReadyHandle);
        string? priorVersion = HostEnvironment.GetVariable(
            TransportFixture.Names.ExpectedApplicationVersion);
        try
        {
            Environment.SetEnvironmentVariable(
                TransportFixture.Names.ApplicationReadyHandle,
                handle);
            Environment.SetEnvironmentVariable(
                TransportFixture.Names.ExpectedApplicationVersion,
                "1.2.3");

            using var signal = new InheritedPipeApplicationReadySignal(TransportFixture.Names);
            uint flags = WindowsPipeHandles.Flags(handle);

            Assert.Equal(0u, flags & 1u);
            Assert.Equal(
                ApplicationReadySignalOutcome.Reported,
                await signal.ReportReadyAsync(
                    ManagedAppVersion.Parse("1.2.3"),
                    TestContext.Current.CancellationToken));
            using var reader = new StreamReader(pipe);
            Assert.Equal(
                "READY:1.2.3",
                await reader.ReadLineAsync(TestContext.Current.CancellationToken));
        }
        finally
        {
            Environment.SetEnvironmentVariable(
                TransportFixture.Names.ApplicationReadyHandle,
                priorHandle);
            Environment.SetEnvironmentVariable(
                TransportFixture.Names.ExpectedApplicationVersion,
                priorVersion);
        }
    }
}
