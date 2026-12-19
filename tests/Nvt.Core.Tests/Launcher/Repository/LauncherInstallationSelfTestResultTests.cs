// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Launcher.Repository;
using Xunit;

namespace Nvt.Core.Tests.Launcher.Repository;

/// <summary>Checks the health projection of terminal query failures.</summary>
public sealed class LauncherInstallationSelfTestResultTests
{
    /// <summary>A failed query is unhealthy, including failures before any observation is available.</summary>
    [Theory]
    [InlineData(LauncherInstallationSelfTestIssue.AppStateMissing)]
    [InlineData(LauncherInstallationSelfTestIssue.AppStateInvalid)]
    [InlineData(LauncherInstallationSelfTestIssue.AppStateUnavailable)]
    [InlineData(LauncherInstallationSelfTestIssue.ManagedRootMismatch)]
    [InlineData(LauncherInstallationSelfTestIssue.AppTransactionPending)]
    [InlineData(LauncherInstallationSelfTestIssue.NoActiveVersion)]
    [InlineData(LauncherInstallationSelfTestIssue.ActiveAdmissionMissing)]
    [InlineData(LauncherInstallationSelfTestIssue.LauncherStateMissing)]
    [InlineData(LauncherInstallationSelfTestIssue.LauncherStateInvalid)]
    [InlineData(LauncherInstallationSelfTestIssue.LauncherStateUnavailable)]
    [InlineData(LauncherInstallationSelfTestIssue.LauncherActivationPending)]
    [InlineData(LauncherInstallationSelfTestIssue.ActiveLauncherMismatch)]
    [InlineData(LauncherInstallationSelfTestIssue.BootstrapInvalid)]
    [InlineData(LauncherInstallationSelfTestIssue.BootstrapUnavailable)]
    [InlineData(LauncherInstallationSelfTestIssue.ActiveLauncherUnavailable)]
    [InlineData(LauncherInstallationSelfTestIssue.ActiveLauncherInvalid)]
    [InlineData(LauncherInstallationSelfTestIssue.ActiveLauncherTampered)]
    [InlineData(LauncherInstallationSelfTestIssue.ActiveLauncherProtocolMismatch)]
    [InlineData(LauncherInstallationSelfTestIssue.ActiveLauncherUnsafePath)]
    [InlineData(LauncherInstallationSelfTestIssue.StateChanged)]
    public void TerminalFailureIsUnhealthy(LauncherInstallationSelfTestIssue issue)
    {
        var result = new LauncherInstallationSelfTestResult(issue, null, null);

        bool healthy = result.IsHealthy;

        Assert.False(healthy);
    }
}
