// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using GeneratedReadStream = Nvt.Core.Tests.Files.GeneratedReadStream;
using TestSymbolicLinks = Nvt.Core.Tests.Files.TestSymbolicLinks;
using Nvt.Core.Launcher.Integration;
using Nvt.Core.Persistence;
using Nvt.Core.TestSupport;
using Xunit;
using static Nvt.Core.Tests.Launcher.Integration.IntegrationTestData;

namespace Nvt.Core.Tests.Launcher.Integration;

/// <summary>Exercises product decoding over bounded files and an in-memory HTTPS response.</summary>
public sealed class UpdateSourcesTests
{
    private static readonly Uri _locator = new("https://updates.example.test/registry.json");
    private static readonly byte[] _publication = """{"Revision":7,"Version":"1.0.1"} """u8.ToArray();

    [Fact]
    public async Task CatalogReadsConfiguredAndRegistrySelectedFilesWithExactIdentities()
    {
        await using TestWorkspace workspace = TestWorkspace.Create();
        byte[] configured = """[{"Patch":1}]"""u8.ToArray();
        byte[] selected = """[{"Patch":2}] """u8.ToArray();
        _ = WriteFixture(workspace, "catalog.json", configured);
        string path = WriteFixture(workspace, "selected.json", selected);
        IUpdateCatalogSource source = UpdateSources.Catalog("catalog.json", selected.Length, DecodeCatalog);

        UpdateCatalogLoadResult root = await source.LoadAsync(workspace.RootPath, TestContext.Current.CancellationToken);
        UpdateCatalogLoadResult exact = await source.LoadCatalogAsync(path, TestContext.Current.CancellationToken);

        Assert.True(root.IsSuccess);
        Assert.Equal(Package(1).Version, Assert.Single(root.Snapshot!.Versions).Version);
        Assert.Equal(Digest(configured), root.ContentIdentity!.Sha256);
        Assert.True(exact.IsSuccess);
        Assert.Equal(Package(2).Version, Assert.Single(exact.Snapshot!.Versions).Version);
        Assert.Equal(Digest(selected), exact.ContentIdentity!.Sha256);
    }

    [Theory]
    [InlineData("{}", 1, UpdateCatalogLoadIssue.CatalogTooLarge)]
    [InlineData("""[{"Patch":1,"Extra":2}]""", 100, UpdateCatalogLoadIssue.InvalidManifest)]
    [InlineData("""[{"Patch":-1}]""", 100, UpdateCatalogLoadIssue.InvalidManifest)]
    public async Task RejectedCatalogPublishesNoSnapshot(string json, int limit, UpdateCatalogLoadIssue expected)
    {
        ArgumentNullException.ThrowIfNull(json);
        await using TestWorkspace workspace = TestWorkspace.Create();
        _ = WriteFixture(workspace, "catalog.json", Encoding.UTF8.GetBytes(json));
        IUpdateCatalogSource source = UpdateSources.Catalog("catalog.json", limit, DecodeCatalog);

        UpdateCatalogLoadResult result = await source.LoadAsync(workspace.RootPath, TestContext.Current.CancellationToken);

        Assert.Equal(expected, result.Issue);
        Assert.Null(result.Snapshot);
        Assert.Null(result.ContentIdentity);
    }

    [Fact]
    public async Task CatalogOverTheVersionLimitIsInvalidFromEitherPath()
    {
        await using TestWorkspace workspace = TestWorkspace.Create();
        byte[] json = JsonSerializer.SerializeToUtf8Bytes(
            Enumerable.Range(1, Limits.MaximumCatalogEntries + 1).Select(patch => new CatalogRow(patch)));
        string path = WriteFixture(workspace, "catalog.json", json);
        IUpdateCatalogSource source = UpdateSources.Catalog("catalog.json", json.Length, DecodeCatalog);
        CancellationToken token = TestContext.Current.CancellationToken;

        UpdateCatalogLoadResult root = await source.LoadAsync(workspace.RootPath, token);
        UpdateCatalogLoadResult exact = await source.LoadCatalogAsync(path, token);

        var expected = new UpdateCatalogLoadResult(null, UpdateCatalogLoadIssue.InvalidManifest);
        Assert.Equal(expected, root);
        Assert.Equal(expected, exact);
    }

    [Fact]
    public async Task OnlyTheFileRegistryReadsALocalPublicationAtTheByteLimit()
    {
        await using TestWorkspace workspace = TestWorkspace.Create();
        string path = WriteFixture(workspace, "registry.json", _publication);
        IUpdateSourceRegistry registry = UpdateSources.FileRegistry(path, _publication.Length, DecodeRegistry);
        IUpdateSourceRegistry https = UpdateSources.HttpsRegistry(path, _publication.Length, DecodeRegistry);

        UpdateSourceRegistryLoadResult result = await registry.LoadAsync(TestContext.Current.CancellationToken);
        UpdateSourceRegistryLoadResult rejected = await https.LoadAsync(TestContext.Current.CancellationToken);

        AssertPublication(result);
        Assert.Equal(UpdateSourceRegistryLoadIssue.UnsafeLocator, rejected.Issue);
        Assert.Null(rejected.Snapshot);
    }

    [Fact]
    public async Task FileRegistryReportsMissingAndOversizedFiles()
    {
        await using TestWorkspace workspace = TestWorkspace.Create();
        string path = workspace.GetPath("registry.json");
        IUpdateSourceRegistry registry = UpdateSources.FileRegistry(path, _publication.Length - 1, DecodeRegistry);

        UpdateSourceRegistryLoadResult missing = await registry.LoadAsync(TestContext.Current.CancellationToken);
        _ = WriteFixture(workspace, "registry.json", _publication);
        UpdateSourceRegistryLoadResult oversized = await registry.LoadAsync(TestContext.Current.CancellationToken);

        Assert.Equal(UpdateSourceRegistryLoadIssue.RegistryMissing, missing.Issue);
        Assert.Equal(UpdateSourceRegistryLoadIssue.RegistryTooLarge, oversized.Issue);
        Assert.Null(oversized.Snapshot);
    }

    [Theory]
    [InlineData("""{"Revision":7,"Version":"1.2"}""")]
    [InlineData("""{"Revision":0,"Version":"1.0.1"}""")]
    public async Task RegistriesRejectInvalidVersionsAndRevisions(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        await using TestWorkspace workspace = TestWorkspace.Create();
        byte[] bytes = Encoding.UTF8.GetBytes(json);
        string path = WriteFixture(workspace, "registry.json", bytes);
        IUpdateSourceRegistry registry = UpdateSources.FileRegistry(path, 128, DecodeRegistry);
        using var handler = new RegistryHandler(_ => RegistryResponse(bytes));

        UpdateSourceRegistryLoadResult result = await registry.LoadAsync(TestContext.Current.CancellationToken);
        UpdateSourceRegistryLoadResult https = await ReadHttpsAsync(handler);

        Assert.Equal(UpdateSourceRegistryLoadIssue.InvalidManifest, result.Issue);
        Assert.Null(result.Snapshot);
        Assert.Equal(result, https);
    }

    [Fact]
    public async Task CatalogDistinguishesInvalidPathsFromMissingFilesAndBlankArguments()
    {
        await using TestWorkspace workspace = TestWorkspace.Create();
        IUpdateCatalogSource source = UpdateSources.Catalog("catalog.json", 128, DecodeCatalog);
        CancellationToken token = TestContext.Current.CancellationToken;

        Assert.Equal(UpdateCatalogLoadIssue.UnsafeSource, (await source.LoadAsync("bad\0root", token)).Issue);
        Assert.Equal(UpdateCatalogLoadIssue.UnsafeSource, (await source.LoadCatalogAsync("catalog.json", token)).Issue);
        Assert.Equal(UpdateCatalogLoadIssue.SourceMissing, (await source.LoadAsync(workspace.RootPath, token)).Issue);
        Assert.Equal(UpdateCatalogLoadIssue.SourceMissing, (await source.LoadCatalogAsync(Path.GetPathRoot(workspace.RootPath)!, token)).Issue);
        await Assert.ThrowsAsync<ArgumentException>(() => source.LoadAsync(" ", token).AsTask());
        await Assert.ThrowsAsync<ArgumentException>(() => source.LoadCatalogAsync("", token).AsTask());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task FileReadersRejectLinkedFilesAndAncestors(bool linkDirectory)
    {
        await using TestWorkspace workspace = TestWorkspace.Create();
        _ = Directory.CreateDirectory(workspace.GetPath("source/child"));
        string target = WriteFixture(workspace, "source/child/catalog.json", _publication);
        string path;
        if (linkDirectory)
        {
            TestSymbolicLinks.CreateDirectoryOrSkip(workspace.GetPath("linked"), workspace.GetPath("source"));
            path = workspace.GetPath("linked/child/catalog.json");
        }
        else
        {
            path = workspace.GetPath("catalog.json");
            TestSymbolicLinks.CreateFileOrSkip(path, target);
        }
        IUpdateCatalogSource source = UpdateSources.Catalog("catalog.json", 128, DecodeCatalog);
        IUpdateSourceRegistry registry = UpdateSources.FileRegistry(path, 128, DecodeRegistry);
        CancellationToken token = TestContext.Current.CancellationToken;

        Assert.Equal(UpdateCatalogLoadIssue.UnsafeSource, (await source.LoadAsync(Path.GetDirectoryName(path)!, token)).Issue);
        Assert.Equal(UpdateCatalogLoadIssue.UnsafeSource, (await source.LoadCatalogAsync(path, token)).Issue);
        Assert.Equal(UpdateSourceRegistryLoadIssue.UnsafeLocator, (await registry.LoadAsync(token)).Issue);
    }

    [Fact]
    public async Task MissingCatalogUnderLinkedRootCannotTriggerFallback()
    {
        await using TestWorkspace workspace = TestWorkspace.Create();
        string root = workspace.GetPath("linked");
        TestSymbolicLinks.CreateDirectoryOrSkip(root, Directory.CreateDirectory(workspace.GetPath("source")).FullName);
        IUpdateCatalogSource source = UpdateSources.Catalog("missing.json", 128, DecodeCatalog);

        UpdateCatalogLoadResult result = await source.LoadAsync(root, TestContext.Current.CancellationToken);

        Assert.Equal(UpdateCatalogLoadIssue.UnsafeSource, result.Issue);
        Assert.Null(result.Snapshot);
    }

    [Fact]
    public async Task EmptyFilesFailBeforeDecoding()
    {
        await using TestWorkspace workspace = TestWorkspace.Create();
        string path = WriteFixture(workspace, "empty.json", []);
        IUpdateCatalogSource source = UpdateSources.Catalog("empty.json", 128, (_, _) => throw new InvalidOperationException());
        IUpdateSourceRegistry registry = UpdateSources.FileRegistry(path, 128, (_, _) => throw new InvalidOperationException());
        CancellationToken token = TestContext.Current.CancellationToken;

        UpdateCatalogLoadResult catalog = await source.LoadAsync(workspace.RootPath, token);
        UpdateSourceRegistryLoadResult publication = await registry.LoadAsync(token);

        Assert.Equal(UpdateCatalogLoadIssue.InvalidManifest, catalog.Issue);
        Assert.Null(catalog.Snapshot);
        Assert.Null(catalog.ContentIdentity);
        Assert.Equal(UpdateSourceRegistryLoadIssue.InvalidManifest, publication.Issue);
        Assert.Null(publication.Snapshot);
    }

    [Fact]
    public async Task ExistingWriterPreventsStablePublicationOnWindows()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows enforces file sharing.");
        await using TestWorkspace workspace = TestWorkspace.Create();
        string path = WriteFixture(workspace, "busy.json", _publication);
        await using var writer = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite);
        IUpdateCatalogSource source = UpdateSources.Catalog("busy.json", 128, DecodeCatalog);
        IUpdateSourceRegistry registry = UpdateSources.FileRegistry(path, 128, DecodeRegistry);

        UpdateCatalogLoadResult catalog = await source.LoadAsync(workspace.RootPath, TestContext.Current.CancellationToken);
        UpdateSourceRegistryLoadResult publication = await registry.LoadAsync(TestContext.Current.CancellationToken);

        Assert.Equal(UpdateCatalogLoadIssue.SourceUnavailable, catalog.Issue);
        Assert.Null(catalog.Snapshot);
        Assert.Equal(UpdateSourceRegistryLoadIssue.RegistryUnavailable, publication.Issue);
        Assert.Null(publication.Snapshot);
    }

    [Fact]
    public async Task FileRegistryDistinguishesUnsafeLocatorFromPermissionDenied()
    {
        await using TestWorkspace workspace = TestWorkspace.Create();
        IUpdateSourceRegistry relative = UpdateSources.FileRegistry("registry.json", 128, DecodeRegistry);
        IUpdateSourceRegistry directory = UpdateSources.FileRegistry(workspace.RootPath, 128, DecodeRegistry);
        CancellationToken token = TestContext.Current.CancellationToken;

        Assert.Equal(UpdateSourceRegistryLoadIssue.UnsafeLocator, (await relative.LoadAsync(token)).Issue);
        UpdateSourceRegistryLoadResult denied = await directory.LoadAsync(token);
        Assert.Equal(UpdateSourceRegistryLoadIssue.PermissionDenied, denied.Issue);
        Assert.Null(denied.Snapshot);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    public async Task BlankRegistriesAreNotConfigured(string? locator)
    {
        IUpdateSourceRegistry file = UpdateSources.FileRegistry(locator, 128, DecodeRegistry);
        IUpdateSourceRegistry https = UpdateSources.HttpsRegistry(locator, 128, DecodeRegistry);
        CancellationToken token = TestContext.Current.CancellationToken;

        Assert.Equal(UpdateSourceRegistryLoadIssue.NotConfigured, (await file.LoadAsync(token)).Issue);
        Assert.Equal(UpdateSourceRegistryLoadIssue.NotConfigured, (await https.LoadAsync(token)).Issue);
    }

    [Fact]
    public async Task CallerCancellationPrecedesPathAndLocatorChecks()
    {
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        CancellationToken token = cancellation.Token;
        IUpdateCatalogSource source = UpdateSources.Catalog("catalog.json", 128, DecodeCatalog);
        IUpdateSourceRegistry file = UpdateSources.FileRegistry(null, 128, DecodeRegistry);
        IUpdateSourceRegistry https = UpdateSources.HttpsRegistry(null, 128, DecodeRegistry);
        IUpdateSourceRegistry configured = UpdateSources.HttpsRegistry(_locator.AbsoluteUri, 128, DecodeRegistry);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => source.LoadAsync("bad\0root", token).AsTask());
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => source.LoadCatalogAsync("relative", token).AsTask());
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => file.LoadAsync(token).AsTask());
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => https.LoadAsync(token).AsTask());
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => configured.LoadAsync(token).AsTask());
    }

    [Fact]
    public async Task HttpsRegistryGetsTheExactPublicationAndLeavesTheClientOpen()
    {
        using var handler = new RegistryHandler(_ => RegistryResponse(_publication));
        using var client = new HttpClient(handler, disposeHandler: false);
        var registry = new UpdateSources.Registry(_locator.AbsoluteUri, _publication.Length, DecodeRegistry, client);

        UpdateSourceRegistryLoadResult result = await registry.LoadAsync(TestContext.Current.CancellationToken);

        AssertPublication(result);
        Assert.Equal(_publication, await client.GetByteArrayAsync(_locator, TestContext.Current.CancellationToken));
        Assert.Equal(2, handler.Requests.Count);
        Assert.All(handler.Requests, uri => Assert.Equal(_locator, uri));
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, UpdateSourceRegistryLoadIssue.AuthenticationRequired)]
    [InlineData(HttpStatusCode.Forbidden, UpdateSourceRegistryLoadIssue.AuthenticationRequired)]
    [InlineData(HttpStatusCode.NotFound, UpdateSourceRegistryLoadIssue.RegistryMissing)]
    [InlineData(HttpStatusCode.ServiceUnavailable, UpdateSourceRegistryLoadIssue.RegistryUnavailable)]
    public async Task HttpsRegistryPreservesReadIssues(HttpStatusCode status, UpdateSourceRegistryLoadIssue issue)
    {
        using var handler = new RegistryHandler(_ => new HttpResponseMessage(status));

        UpdateSourceRegistryLoadResult result = await ReadHttpsAsync(handler);

        Assert.Equal(issue, result.Issue);
        Assert.Null(result.Snapshot);
    }

    [Fact]
    public async Task HttpsRegistryRejectsAnOtherwiseValidPublicationOneByteOverTheLimit()
    {
        using var handler = new RegistryHandler(_ => RegistryResponse(_publication));

        UpdateSourceRegistryLoadResult result = await ReadHttpsAsync(handler, _publication.Length - 1);

        Assert.Equal(UpdateSourceRegistryLoadIssue.RegistryTooLarge, result.Issue);
        Assert.Null(result.Snapshot);
    }

    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 32)]
    public async Task HttpsRegistryStopsAtHeadersOrTheFirstExcessByte(bool declared, int expectedRead)
    {
        await using var stream = new GeneratedReadStream(4096, maximumReadSize: 3, canSeek: declared);
        using var handler = new RegistryHandler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(stream) });

        UpdateSourceRegistryLoadResult result = await ReadHttpsAsync(handler, 31);

        Assert.Equal(UpdateSourceRegistryLoadIssue.RegistryTooLarge, result.Issue);
        Assert.Null(result.Snapshot);
        Assert.Equal(expectedRead, stream.TotalBytesRead);
    }

    [Theory]
    [InlineData("http://updates.example.test/registry.json")]
    [InlineData("https://user@updates.example.test/registry.json")]
    [InlineData("https://updates.example.test/registry.json#part")]
    [InlineData("registry.json")]
    public async Task HttpsRegistryRejectsUnsafeLocatorsBeforeSending(string locator)
    {
        using var handler = new RegistryHandler(_ => RegistryResponse(_publication));
        using var client = new HttpClient(handler, disposeHandler: false);
        var registry = new UpdateSources.Registry(locator, 128, DecodeRegistry, client);
        IUpdateSourceRegistry configured = UpdateSources.HttpsRegistry(locator, 128, DecodeRegistry);

        UpdateSourceRegistryLoadResult result = await registry.LoadAsync(TestContext.Current.CancellationToken);

        Assert.Equal(UpdateSourceRegistryLoadIssue.UnsafeLocator, result.Issue);
        Assert.Null(result.Snapshot);
        Assert.Empty(handler.Requests);
        Assert.Equal(result, await configured.LoadAsync(TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("http://updates.example.test/file")]
    [InlineData("https://user@updates.example.test/file")]
    [InlineData("/file#part")]
    public async Task MissingOrUnsafeRedirectStopsBeforeTheNextRequest(string? target)
    {
        using var handler = new RegistryHandler(_ => Redirect(HttpStatusCode.Redirect, target));

        UpdateSourceRegistryLoadResult result = await ReadHttpsAsync(handler);

        Assert.Equal(UpdateSourceRegistryLoadIssue.UnsafeLocator, result.Issue);
        Assert.Null(result.Snapshot);
        Assert.Equal(_locator, Assert.Single(handler.Requests));
    }

    [Theory]
    [InlineData(5)]
    [InlineData(6)]
    public async Task HttpsRegistryFollowsAtMostFiveRedirects(int redirects)
    {
        using var handler = new RegistryHandler(call => call > redirects
            ? RegistryResponse(_publication)
            : Redirect(HttpStatusCode.TemporaryRedirect, call == 1 ? "https://mirror.example.test/start" : $"hop-{call}"));

        UpdateSourceRegistryLoadResult result = await ReadHttpsAsync(handler);

        Assert.Equal(6, handler.Requests.Count);
        Assert.Equal(new Uri("https://mirror.example.test/hop-5"), handler.Requests[^1]);
        if (redirects == 5)
        {
            AssertPublication(result);
        }
        else
        {
            Assert.Equal(UpdateSourceRegistryLoadIssue.RegistryUnavailable, result.Issue);
            Assert.Null(result.Snapshot);
        }
    }

    [Theory]
    [InlineData("text/html", "Sign in", UpdateSourceRegistryLoadIssue.AuthenticationRequired)]
    [InlineData("application/octet-stream", "\uFEFF  \r\n\t<HtmL lang=en>", UpdateSourceRegistryLoadIssue.AuthenticationRequired)]
    [InlineData("application/json", "  <!DOCtype HTML>", UpdateSourceRegistryLoadIssue.AuthenticationRequired)]
    [InlineData("application/json", "<svg></svg>", UpdateSourceRegistryLoadIssue.InvalidManifest)]
    [InlineData("application/json", "", UpdateSourceRegistryLoadIssue.InvalidManifest)]
    public async Task RedirectedResponsesDistinguishSignInFromInvalidJson(
        string mediaType, string body, UpdateSourceRegistryLoadIssue expected)
    {
        ArgumentNullException.ThrowIfNull(mediaType);
        ArgumentNullException.ThrowIfNull(body);
        using var handler = new RegistryHandler(call => call == 1
            ? Redirect(HttpStatusCode.SeeOther, "signin")
            : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, mediaType) });

        UpdateSourceRegistryLoadResult result = await ReadHttpsAsync(handler);

        Assert.Equal(2, handler.Requests.Count);
        Assert.Equal(expected, result.Issue);
        Assert.Null(result.Snapshot);
    }

    [Fact]
    public async Task CallerCancellationDuringTheBodyPropagates()
    {
        using CancellationTokenSource cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        await using var stream = new GeneratedReadStream(128, maximumReadSize: 1, canSeek: false)
        {
            AfterRead = (_, _) => cancellation.Cancel(),
        };
        using var handler = new RegistryHandler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(stream) });
        using var client = new HttpClient(handler, disposeHandler: false);
        var registry = new UpdateSources.Registry(_locator.AbsoluteUri, 128, DecodeRegistry, client);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => registry.LoadAsync(cancellation.Token).AsTask());
        Assert.Equal(1, stream.TotalBytesRead);
    }

    [Fact]
    public async Task RedirectAndBodyShareOneFortyFiveSecondDeadline()
    {
        ManualTimeProvider clock = Clock();
        await using var stream = new GeneratedReadStream(128, maximumReadSize: 1, canSeek: false)
        {
            AfterRead = (_, _) => clock.Advance(TimeSpan.FromSeconds(1)),
        };
        using var handler = new RegistryHandler(call =>
        {
            if (call == 1)
            {
                clock.Advance(TimeSpan.FromSeconds(44));
                return Redirect(HttpStatusCode.PermanentRedirect, "mirror");
            }
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(stream) };
        });
        using var client = new HttpClient(handler, disposeHandler: false);
        var registry = new UpdateSources.Registry(_locator.AbsoluteUri, 128, DecodeRegistry, client, clock);

        UpdateSourceRegistryLoadResult result = await registry.LoadAsync(TestContext.Current.CancellationToken);

        Assert.Equal(2, handler.Requests.Count);
        Assert.Equal(1, stream.TotalBytesRead);
        Assert.Equal(UpdateSourceRegistryLoadIssue.RegistryTimedOut, result.Issue);
        Assert.Null(result.Snapshot);
    }

    private static async Task<UpdateSourceRegistryLoadResult> ReadHttpsAsync(RegistryHandler handler, int maximumBytes = 128)
    {
        using var client = new HttpClient(handler, disposeHandler: false);
        var registry = new UpdateSources.Registry(_locator.AbsoluteUri, maximumBytes, DecodeRegistry, client);
        return await registry.LoadAsync(TestContext.Current.CancellationToken);
    }

    private static HttpResponseMessage RegistryResponse(byte[] bytes)
    {
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) };
    }

    private static HttpResponseMessage Redirect(HttpStatusCode status, string? target)
    {
        return new HttpResponseMessage(status)
        {
            Headers = { Location = target is null ? null : new Uri(target, UriKind.RelativeOrAbsolute) },
        };
    }

    private static string WriteFixture(TestWorkspace workspace, string fileName, byte[] bytes)
    {
        string path = workspace.GetPath(fileName);
        TestFiles.WriteAllBytes(path, bytes);
        return path;
    }

    private static string Digest(byte[] bytes)
    {
        return Convert.ToHexStringLower(SHA256.HashData(bytes));
    }

    private static void AssertPublication(UpdateSourceRegistryLoadResult result)
    {
        Assert.True(result.IsSuccess);
        Assert.Equal(7, result.Snapshot!.RegistryRevision);
        Assert.Equal(Digest(_publication), result.Snapshot.ContentDigest);
    }

    private static UpdateCatalogLoadResult DecodeCatalog(ReadOnlyMemory<byte> bytes, string digest)
    {
        CatalogRow[] rows = LocalJsonDocument.DeserializeStrict<CatalogRow[]>(bytes.Span) ?? throw new JsonException();
        return new(UpdateCatalogSnapshot.Create(Limits, [.. rows.Select(row => Package(row.Patch))]),
            UpdateCatalogLoadIssue.None, new(1, digest));
    }

    private static UpdateSourceRegistrySnapshot DecodeRegistry(ReadOnlyMemory<byte> bytes, string digest)
    {
        RegistryDocument row = LocalJsonDocument.DeserializeStrict<RegistryDocument>(bytes.Span) ?? throw new JsonException();
        return UpdateSourceRegistrySnapshot.Create(Limits, Descriptor(), "fixture-registry", row.Revision, PublishedAt,
            UpdateCatalogPublicationAssertion.Create(row.Version, 1, Hash), digest, [Entry()]);
    }

    private sealed record CatalogRow(int Patch);
    private sealed record RegistryDocument(long Revision, string Version);

    private sealed class RegistryHandler(Func<int, HttpResponseMessage> respond) : HttpMessageHandler
    {
        internal List<Uri> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);
            Assert.Equal(HttpMethod.Get, request.Method);
            Requests.Add(Assert.IsType<Uri>(request.RequestUri));
            if (Requests.Count == 1)
            {
                Assert.Equal(_locator, request.RequestUri);
                Assert.Equal("application/json", Assert.Single(request.Headers.Accept).MediaType);
            }
            return Task.FromResult(respond(Requests.Count));
        }
    }
}
