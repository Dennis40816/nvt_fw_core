// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Reflection;
using System.Reflection.Emit;
using Nvt.Core.Launcher.Contracts;
using Xunit;

namespace Nvt.Core.Tests.Launcher.Contracts;

/// <summary>Verifies that the managed version is read from the single assembly metadata value.</summary>
public sealed class ManagedAppVersionAssemblyTests
{
    /// <summary>The stable version comes from the metadata value, whatever the display version says.</summary>
    [Theory]
    [InlineData("1.3.0-g.0")]
    [InlineData("1.3.0")]
    public void AssemblyBuildMetadataSuppliesStableIdentity(string displayVersion)
    {
        AssemblyBuilder assembly = CreateAssembly(displayVersion, "1.3.0");

        Assert.Equal(displayVersion, assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion);
        Assert.Equal("1.3.0", ManagedAppVersion.FromAssembly(assembly).ToString());
    }

    /// <summary>A null assembly is rejected with the public parameter name.</summary>
    [Fact]
    public void FromAssemblyRejectsNull()
    {
        var exception = Assert.Throws<ArgumentNullException>(() => ManagedAppVersion.FromAssembly(null!));

        Assert.Equal("assembly", exception.ParamName);
    }

    /// <summary>A missing or duplicated metadata value is rejected.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void AmbiguousAssemblyBuildMetadataFailsClosed(int metadataCount)
    {
        AssemblyBuilder assembly = CreateAssembly("1.3.0", [.. Enumerable.Repeat("1.3.0", metadataCount)]);

        Assert.Throws<InvalidOperationException>(() => ManagedAppVersion.FromAssembly(assembly));
    }

    /// <summary>A metadata value that is not a canonical version is rejected.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("1.3.0-g.0")]
    [InlineData("1.3.0.0")]
    [InlineData("01.3.0")]
    public void InvalidAssemblyBuildMetadataFailsClosed(string? versionCore)
    {
        AssemblyBuilder assembly = CreateAssembly("1.3.0", versionCore);

        Assert.Throws<FormatException>(() => ManagedAppVersion.FromAssembly(assembly));
    }

    private static AssemblyBuilder CreateAssembly(string displayVersion, params string?[] versionCores)
    {
        AssemblyBuilder assembly = AssemblyBuilder.DefineDynamicAssembly(
            new AssemblyName($"VersionIdentityTest{Guid.NewGuid():N}"), AssemblyBuilderAccess.RunAndCollect);
        assembly.SetCustomAttribute(new CustomAttributeBuilder(
            typeof(AssemblyInformationalVersionAttribute).GetConstructor([typeof(string)])!, [displayVersion]));
        foreach (string? versionCore in versionCores)
        {
            assembly.SetCustomAttribute(new CustomAttributeBuilder(
                typeof(AssemblyMetadataAttribute).GetConstructor([typeof(string), typeof(string)])!,
                ["VersionCore", versionCore]));
        }
        return assembly;
    }
}
