// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Launcher.Recovery;
using Nvt.Core.Tests.Launcher.Contracts;
using Xunit;

namespace Nvt.Core.Tests.Launcher.Recovery;

/// <summary>Checks setup composition names before any filesystem work.</summary>
public sealed class ManagedSetupLayoutTests
{
    /// <summary>A layout requires a product descriptor.</summary>
    [Fact]
    public void NullDescriptorIsRejected()
    {
        ArgumentNullException error = Assert.Throws<ArgumentNullException>(() =>
            new ManagedSetupLayout(null!, "Distribution.exe", "seed.json", ".probe-"));

        Assert.Equal("descriptor", error.ParamName);
    }

    /// <summary>Each configurable name must be a single nonempty filename.</summary>
    [Theory]
    [InlineData(null, "seed.json", ".probe-", "distributionLauncherFileName")]
    [InlineData("", "seed.json", ".probe-", "distributionLauncherFileName")]
    [InlineData("bin/Distribution.exe", "seed.json", ".probe-", "distributionLauncherFileName")]
    [InlineData("Distribution.exe", null, ".probe-", "seedFileName")]
    [InlineData("Distribution.exe", "", ".probe-", "seedFileName")]
    [InlineData("Distribution.exe", "config/seed.json", ".probe-", "seedFileName")]
    [InlineData("Distribution.exe", "seed.json", null, "writeProbePrefix")]
    [InlineData("Distribution.exe", "seed.json", "", "writeProbePrefix")]
    [InlineData("Distribution.exe", "seed.json", "probes/write-", "writeProbePrefix")]
    public void InvalidFileNameIsRejected(string? distribution, string? seed, string? probe, string parameter)
    {
        ArgumentException error = Assert.Throws<ArgumentException>(() =>
            new ManagedSetupLayout(ContractFixture.Descriptor, distribution!, seed!, probe!));

        Assert.Equal(parameter, error.ParamName);
    }

    /// <summary>Root files cannot collide with each other or the reserved root entries, regardless of case.</summary>
    [Theory]
    [InlineData("seed.json", "SEED.JSON")]
    [InlineData("fixtureproduct.bootstrap.EXE", "seed.json")]
    [InlineData("Distribution.exe", "fixtureproduct.bootstrap.EXE")]
    [InlineData("VERSIONS", "seed.json")]
    [InlineData("Distribution.exe", "VERSIONS")]
    [InlineData(".STAGING", "seed.json")]
    [InlineData("Distribution.exe", ".STAGING")]
    public void RootNameCollisionIsRejected(string distribution, string seed)
    {
        ArgumentException error = Assert.Throws<ArgumentException>(() =>
            new ManagedSetupLayout(ContractFixture.Descriptor, distribution, seed, ".probe-"));

        Assert.Equal("Setup root names must be distinct.", error.Message);
    }
}
