// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Text.Json;
using Nvt.Core.Launcher.Recovery;
using Nvt.Core.Launcher.Setup;
using Nvt.Core.TestSupport;
using Nvt.Core.Tests.Launcher.Contracts;
using Nvt.Core.Tests.Launcher.Repository;
using Nvt.Core.Tests.Launcher.Verification;
using Xunit;

namespace Nvt.Core.Tests.Launcher.Recovery;

/// <summary>Checks the refusal answers exposed to hosts by embedded payload observation.</summary>
public sealed class EmbeddedPayloadRefusalTests
{
    /// <summary>An absent, inaccessible or failing descriptor cannot be observed completely.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task DescriptorResourceFailureReturnsUnavailable(int failure)
    {
        using var workspace = TestWorkspace.Create();
        var source = Source(workspace.GetPath("launcher.exe"), openDescriptor: () => Resource(failure));

        var result = await source.AdmitEntryAsync(TestContext.Current.CancellationToken);

        Assert.Equal(ManagedDistributionPayloadIssue.Unavailable, result.Issue);
        Assert.Null(result.Bootstrap);
    }

    /// <summary>The mandatory strict reader can reject otherwise bounded descriptor bytes.</summary>
    [Fact]
    public async Task DescriptorReaderRejectionReturnsInvalid()
    {
        using var workspace = TestWorkspace.Create();
        var source = Source(workspace.GetPath("launcher.exe"), reader: new DescriptorReader(() => null));

        var result = await source.AdmitEntryAsync(TestContext.Current.CancellationToken);

        Assert.Equal(ManagedDistributionPayloadIssue.Invalid, result.Issue);
        Assert.Null(result.Bootstrap);
    }

    /// <summary>A strict reader's malformed JSON exception is a descriptor admission refusal.</summary>
    [Fact]
    public async Task DescriptorReaderJsonFailureReturnsInvalid()
    {
        using var workspace = TestWorkspace.Create();
        var source = Source(workspace.GetPath("launcher.exe"),
            reader: new DescriptorReader(() => throw new JsonException("Malformed descriptor.")));

        var result = await source.AdmitEntryAsync(TestContext.Current.CancellationToken);

        Assert.Equal(ManagedDistributionPayloadIssue.Invalid, result.Issue);
        Assert.Null(result.Bootstrap);
    }

    /// <summary>Each embedded resource must be readable to pass entry admission.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task UnreadableResourceReturnsInvalid(bool descriptor)
    {
        using var workspace = TestWorkspace.Create();
        using var unreadable = new ObservedPackageStream([1, 2, 3]) { Readable = false };
        var source = Source(workspace.GetPath("launcher.exe"),
            openDescriptor: descriptor ? () => unreadable : null,
            openBootstrap: descriptor ? null : () => unreadable);

        var result = await source.AdmitEntryAsync(TestContext.Current.CancellationToken);

        Assert.Equal(ManagedDistributionPayloadIssue.Invalid, result.Issue);
        Assert.Null(result.Bootstrap);
        Assert.True(unreadable.WasDisposed);
    }

    /// <summary>Entry admission requires observable Bootstrap resource metadata.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task BootstrapResourceFailureReturnsUnavailable(int failure)
    {
        using var workspace = TestWorkspace.Create();
        var source = Source(workspace.GetPath("launcher.exe"), openBootstrap: () => Resource(failure));

        var result = await source.AdmitEntryAsync(TestContext.Current.CancellationToken);

        Assert.Equal(ManagedDistributionPayloadIssue.Unavailable, result.Issue);
        Assert.Null(result.Bootstrap);
    }

    /// <summary>Loss of Bootstrap observation after review remains unavailable during exact capture.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task BootstrapReadFailureAfterInspectionReturnsUnavailable(int failure)
    {
        SetupFixture.RequireNative();
        using var workspace = TestWorkspace.Create();
        string launcher = workspace.GetPath("launcher.exe");
        TestFiles.WriteAllBytes(launcher, RepositoryFixture.PortableExecutable());
        var resources = new Queue<Func<Stream?>>(
            [Bootstrap, Bootstrap, Bootstrap, () => Resource(failure), Bootstrap, () => Resource(failure)]);
        var source = Source(launcher, openBootstrap: () => resources.Dequeue()());
        var inspected = await source.InspectAsync(TestContext.Current.CancellationToken);
        Assert.True(inspected.IsSuccess, inspected.Issue.ToString());

        var unavailable = await source.InspectAsync(TestContext.Current.CancellationToken);
        var captured = await source.CaptureExactAsync(inspected.Identity!, TestContext.Current.CancellationToken);
        using var capture = captured.Capture;

        Assert.Equal(ManagedDistributionPayloadIssue.Unavailable, unavailable.Issue);
        Assert.Null(unavailable.Identity);
        Assert.Equal(ManagedDistributionPayloadIssue.Unavailable, captured.Issue);
        Assert.Null(capture);
    }

    /// <summary>A Bootstrap length change between metadata and content is invalid, or changed after review.</summary>
    [Fact]
    public async Task BootstrapLengthChangeIsInvalidDuringInspectionAndChangedDuringCapture()
    {
        SetupFixture.RequireNative();
        using var workspace = TestWorkspace.Create();
        string launcher = workspace.GetPath("launcher.exe");
        TestFiles.WriteAllBytes(launcher, RepositoryFixture.PortableExecutable());
        var resources = new Queue<byte[]>([[1, 2, 3], [1, 2, 3], [1, 2, 3], [1, 2], [1, 2, 3], [1, 2]]);
        var source = Source(launcher, openBootstrap: () => new MemoryStream(resources.Dequeue(), writable: false));
        var inspected = await source.InspectAsync(TestContext.Current.CancellationToken);
        Assert.True(inspected.IsSuccess, inspected.Issue.ToString());

        var invalid = await source.InspectAsync(TestContext.Current.CancellationToken);
        var captured = await source.CaptureExactAsync(inspected.Identity!, TestContext.Current.CancellationToken);
        using var capture = captured.Capture;

        Assert.Equal(ManagedDistributionPayloadIssue.Invalid, invalid.Issue);
        Assert.Null(invalid.Identity);
        Assert.Equal(ManagedDistributionPayloadIssue.Changed, captured.Issue);
        Assert.Null(capture);
    }

    /// <summary>Descriptor rejection after a successful inspection invalidates the reviewed payload.</summary>
    [Fact]
    public async Task DescriptorRejectionIsInvalidDuringInspectionAndChangedDuringCapture()
    {
        SetupFixture.RequireNative();
        using var workspace = TestWorkspace.Create();
        string launcher = workspace.GetPath("launcher.exe");
        TestFiles.WriteAllBytes(launcher, RepositoryFixture.PortableExecutable());
        ManagedSetupPayloadDescriptor? descriptor = Descriptor();
        var source = Source(launcher, reader: new DescriptorReader(() => descriptor));
        var inspected = await source.InspectAsync(TestContext.Current.CancellationToken);
        Assert.True(inspected.IsSuccess, inspected.Issue.ToString());
        descriptor = null;

        var invalid = await source.InspectAsync(TestContext.Current.CancellationToken);
        var captured = await source.CaptureExactAsync(inspected.Identity!, TestContext.Current.CancellationToken);
        using var capture = captured.Capture;

        Assert.Equal(ManagedDistributionPayloadIssue.Invalid, invalid.Issue);
        Assert.Null(invalid.Identity);
        Assert.Equal(ManagedDistributionPayloadIssue.Changed, captured.Issue);
        Assert.Null(capture);
    }

    /// <summary>An absent Launcher prevents complete inspection even when its resources are valid.</summary>
    [Fact]
    public async Task MissingLauncherReturnsUnavailable()
    {
        SetupFixture.RequireNative();
        using var workspace = TestWorkspace.Create();
        var source = Source(workspace.GetPath("launcher.exe"));

        var result = await source.InspectAsync(TestContext.Current.CancellationToken);

        Assert.Equal(ManagedDistributionPayloadIssue.Unavailable, result.Issue);
        Assert.Null(result.Identity);
    }

    /// <summary>Exclusive access acquired after review prevents observation and exact capture.</summary>
    [Fact]
    public async Task LockedLauncherAfterInspectionReturnsUnavailable()
    {
        SetupFixture.RequireNative();
        using var workspace = TestWorkspace.Create();
        string launcher = workspace.GetPath("launcher.exe");
        TestFiles.WriteAllBytes(launcher, RepositoryFixture.PortableExecutable());
        var source = Source(launcher);
        var inspected = await source.InspectAsync(TestContext.Current.CancellationToken);
        Assert.True(inspected.IsSuccess, inspected.Issue.ToString());
        using var locked = new FileStream(launcher, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        var unavailable = await source.InspectAsync(TestContext.Current.CancellationToken);
        var captured = await source.CaptureExactAsync(inspected.Identity!, TestContext.Current.CancellationToken);
        using var capture = captured.Capture;

        Assert.Equal(ManagedDistributionPayloadIssue.Unavailable, unavailable.Issue);
        Assert.Null(unavailable.Identity);
        Assert.Equal(ManagedDistributionPayloadIssue.Unavailable, captured.Issue);
        Assert.Null(capture);
    }

    /// <summary>A damaged executable fails strict admission rather than yielding a payload identity.</summary>
    [Fact]
    public async Task MalformedLauncherReturnsInvalid()
    {
        SetupFixture.RequireNative();
        using var workspace = TestWorkspace.Create();
        string launcher = workspace.GetPath("launcher.exe");
        TestFiles.WriteAllBytes(launcher, new byte[128]);
        var source = Source(launcher);

        var result = await source.InspectAsync(TestContext.Current.CancellationToken);

        Assert.Equal(ManagedDistributionPayloadIssue.Invalid, result.Issue);
        Assert.Null(result.Identity);
    }

    /// <summary>Cancellation during descriptor admission escapes every public operation as cancellation.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task DescriptorReadCancellationPropagates(int operation)
    {
        using var workspace = TestWorkspace.Create();
        using var cancellation = new CancellationTokenSource();
        var source = Source(workspace.GetPath("launcher.exe"), openDescriptor: () =>
        {
            cancellation.Cancel();
            return new MemoryStream("descriptor"u8.ToArray(), writable: false);
        });
        Func<Task> act = operation switch
        {
            0 => async () => { await source.AdmitEntryAsync(cancellation.Token); },
            1 => async () => { await source.InspectAsync(cancellation.Token); },
            _ => async () =>
            {
                var result = await source.CaptureExactAsync(SetupFixture.PayloadIdentity(), cancellation.Token);
                using var capture = result.Capture;
            },
        };

        var exception = await Assert.ThrowsAnyAsync<OperationCanceledException>(act);

        Assert.Equal(cancellation.Token, exception.CancellationToken);
    }

    private static EmbeddedManagedDistributionPayloadSource Source(string launcher,
        Func<Stream?>? openDescriptor = null, Func<Stream?>? openBootstrap = null,
        IManagedSetupPayloadDescriptorReader? reader = null) => new(launcher,
            openDescriptor ?? (() => new MemoryStream("descriptor"u8.ToArray(), writable: false)),
            openBootstrap ?? Bootstrap, ContractFixture.Descriptor,
            reader ?? new DescriptorReader(Descriptor), SetupFixture.Ceiling, 200_000_000);

    private static MemoryStream Bootstrap() => new MemoryStream(new byte[] { 1, 2, 3 }, writable: false);

    private static ObservedPackageStream? Resource(int failure) => failure switch
    {
        0 => null,
        1 => throw new IOException("Resource could not be opened."),
        _ => new ObservedPackageStream([1, 2, 3]) { ReadFault = new IOException("Resource read failed.") },
    };

    private static ManagedSetupPayloadDescriptor Descriptor() => new("1.0.4", new string('c', 40),
        new(SetupFixture.Layout.BootstrapFileName, 3, SetupFixture.Hash(new byte[] { 1, 2, 3 }), new string('c', 40)));

    private sealed class DescriptorReader(Func<ManagedSetupPayloadDescriptor?> read) : IManagedSetupPayloadDescriptorReader
    {
        public ManagedSetupPayloadDescriptor? ReadValidated(ReadOnlyMemory<byte> exactBytes) => read();
    }
}
