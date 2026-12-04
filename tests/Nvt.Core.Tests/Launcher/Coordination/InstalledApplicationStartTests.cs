// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Launcher.Activation;
using Nvt.Core.Launcher.Contracts;
using Nvt.Core.Launcher.Coordination;
using Nvt.Core.TestSupport;
using Xunit;

namespace Nvt.Core.Tests.Launcher.Coordination;

/// <summary>Keeps named-application start coverage on the activation API used by the repository clients.</summary>
public sealed class InstalledApplicationStartTests
{
    /// <summary>Each supplied product starts its exact executable through contained READY supervision.</summary>
    [Theory]
    [InlineData("Synthetic Editor", "SyntheticEditor.exe")]
    [InlineData("Synthetic Inspector", "bin/SyntheticInspector.exe")]
    public async Task NamedInstalledAppsUseContainedReadyPath(string productId, string executable)
    {
        using var workspace = TestWorkspace.Create();
        string root = workspace.GetPath("managed");
        string source = workspace.GetPath("source");
        var product = new ProductDescriptor(productId, "win-x64", "synthetic.registry", executable,
            "launcher/SyntheticLauncher.exe", "StableEntry.exe", version => $"Synthetic-{version}", CoordinationFixture.Product.ProtocolNames);
        var version = ManagedAppVersion.Parse("2.3.4");
        var admission = new ManagedVersionAdmission(version, $"{productId}|{version}", new string('a', 64));
        var initial = VersionManagerState.Create(source, version, version, [admission], null, null, false,
            managedRootIdentity: root);
        using var store = new CoordinationStateStore(initial);
        var repository = new TraceApplicationRepository(store, product);
        var process = new TraceApplicationProcess(store);
        var activation = new ManagedActivationCoordinator(root, store, repository, process);

        ManagedLauncherResult started = await activation.RunAsync(TestContext.Current.CancellationToken);

        Assert.Equal(ManagedLauncherOutcome.Ready, started.Outcome);
        Assert.Equal(version, Assert.Single(process.Starts));
        Assert.Equal(CoordinationStateCodec.Encode(initial), CoordinationStateCodec.Encode(store.State));
        Assert.All(repository.Leases, lease => Assert.True(lease.Disposed));
        Assert.False(Directory.Exists(root));
    }
}
