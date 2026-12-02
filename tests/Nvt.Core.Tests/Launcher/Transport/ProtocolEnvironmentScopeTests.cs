// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Hosting;
using Nvt.Core.Tests.Processes;
using Xunit;

namespace Nvt.Core.Tests.Launcher.Transport;

/// <summary>Pins what the environment scope restores after later changes and failures.</summary>
[Collection(ProcessSerialCollection.Name)]
public sealed class ProtocolEnvironmentScopeTests
{
    /// <summary>Present and absent variables regain their originals after later changes and duplicate inputs.</summary>
    [Fact]
    public void DisposalRestoresOriginalValuesAfterRepeatedChanges()
    {
        string present = UniqueKey();
        string absent = UniqueKey();
        string later = UniqueKey();
        using var original = new ProtocolEnvironmentScope((present, "original"), (absent, null), (later, "later-original"));
        using (var environment = new ProtocolEnvironmentScope((present, "first"), (absent, "created"), (present, "second")))
        {
            Assert.Equal("second", HostEnvironment.GetVariable(present));
            Assert.Equal("created", HostEnvironment.GetVariable(absent));
            environment.Set(present, null);
            environment.Set(later, "later-change");
            environment.Set(later, "later-again");
            Assert.Null(HostEnvironment.GetVariable(present));
            Assert.Equal("later-again", HostEnvironment.GetVariable(later));
        }
        Assert.Equal("original", HostEnvironment.GetVariable(present));
        Assert.Null(HostEnvironment.GetVariable(absent));
        Assert.Equal("later-original", HostEnvironment.GetVariable(later));
    }

    /// <summary>A later invalid constructor change rolls back every earlier applied value.</summary>
    [Fact]
    public void ConstructorFailureRestoresEarlierChanges()
    {
        string key = UniqueKey();
        using var original = new ProtocolEnvironmentScope((key, "original"));
        Assert.Throws<ArgumentException>(() =>
        {
            using var environment = new ProtocolEnvironmentScope((key, "changed"), ("invalid=variable", "invalid"));
        });
        Assert.Equal("original", HostEnvironment.GetVariable(key));
    }

    /// <summary>A failed later change leaves the scope usable and disposal still restores earlier changes.</summary>
    [Fact]
    public void FailedSetStillAllowsRestorationAndFurtherChanges()
    {
        string key = UniqueKey();
        using var original = new ProtocolEnvironmentScope((key, "original"));
        using (var environment = new ProtocolEnvironmentScope((key, "changed")))
        {
            Assert.Throws<ArgumentException>(() => environment.Set("invalid=variable", "invalid"));
            environment.Set(key, "after-failure");
            Assert.Equal("after-failure", HostEnvironment.GetVariable(key));
        }
        Assert.Equal("original", HostEnvironment.GetVariable(key));
    }

    /// <summary>A later change through another spelling of a name is undone, including a name the platform cuts.</summary>
    [Fact]
    public void LaterChangesThroughAnotherSpellingAreUndone()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Case-insensitive variable names require Windows.");
        string key = UniqueKey();
        using var original = new ProtocolEnvironmentScope((key, "original"));
        using (var environment = new ProtocolEnvironmentScope())
        {
            environment.Set(key, "first");
            environment.Set(key.ToLowerInvariant(), "second");
            environment.Set(key + "\0tail", "third");
        }
        Assert.Equal("original", HostEnvironment.GetVariable(key));
    }

    private static string UniqueKey() => "CORE_TEST_SCOPE_" + Guid.NewGuid().ToString("N");
}
