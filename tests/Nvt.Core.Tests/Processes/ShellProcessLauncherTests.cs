// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Diagnostics;
using Nvt.Core.Processes;
using Nvt.Core.SourceFileNavigation;
using Xunit;

namespace Nvt.Core.Tests.Processes;

/// <summary>Checks shell launch admission without activating a real shell target.</summary>
public sealed class ShellProcessLauncherTests
{
    /// <summary>A missing start configuration is rejected before shell activation.</summary>
    [Fact]
    public void NullStartInfoIsRejected()
    {
        ArgumentNullException error = Assert.Throws<ArgumentNullException>(() =>
            ShellProcessLauncher.Start(null!));

        Assert.Equal("startInfo", error.ParamName);
    }

    /// <summary>Executable launches belong to the ordinary process launch gate.</summary>
    [Fact]
    public void NonShellExecutionIsRejected()
    {
        ProcessStartInfo startInfo = CaptureDefaultOpen();
        startInfo.UseShellExecute = false;

        InvalidOperationException failure = Assert.Throws<InvalidOperationException>(() =>
            ShellProcessLauncher.Start(startInfo));

        Assert.Equal("Shell activation requires shell execution and no redirected streams.", failure.Message);
    }

    /// <summary>Every redirected standard stream is rejected before shell activation.</summary>
    [Theory]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, true)]
    public void RedirectedStreamsAreRejected(bool input, bool output, bool error)
    {
        ProcessStartInfo startInfo = CaptureDefaultOpen();
        startInfo.RedirectStandardInput = input;
        startInfo.RedirectStandardOutput = output;
        startInfo.RedirectStandardError = error;

        InvalidOperationException failure = Assert.Throws<InvalidOperationException>(() =>
            ShellProcessLauncher.Start(startInfo));

        Assert.Equal("Shell activation requires shell execution and no redirected streams.", failure.Message);
    }

    // The start information that OpenDefault builds. The empty path opens nothing if a check is lost.
    private static ProcessStartInfo CaptureDefaultOpen()
    {
        ProcessStartInfo? captured = null;
        SourceFileNavigator.OpenDefault(string.Empty, startInfo =>
        {
            captured = startInfo;
            return null;
        });
        return Assert.IsType<ProcessStartInfo>(captured);
    }
}
