// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Net;
using System.Text;
using System.Text.Json;
using Nvt.Core.Files;
using Nvt.Core.Launcher.Contracts;
using Nvt.Core.Launcher.Persistence;
using Nvt.Core.Launcher.Repository;
using CatalogIssue = Nvt.Core.Launcher.Integration.UpdateCatalogLoadIssue;
using RegistryIssue = Nvt.Core.Launcher.Integration.UpdateSourceRegistryLoadIssue;

namespace Nvt.Core.Launcher.Integration;

/// <summary>Stable result category for configured-folder catalog discovery.</summary>
public enum UpdateCatalogLoadIssue
{
    /// <summary>No issue occurred.</summary>
    None,
    /// <summary>The configured folder or root catalog is absent.</summary>
    SourceMissing,
    /// <summary>The configured source could not be read.</summary>
    SourceUnavailable,
    /// <summary>The configured source exists but the current user cannot read it.</summary>
    PermissionDenied,
    /// <summary>The source or catalog path is malformed or crosses a reparse point.</summary>
    UnsafeSource,
    /// <summary>The catalog exceeds its raw byte ceiling.</summary>
    CatalogTooLarge,
    /// <summary>The catalog JSON or admitted values are invalid.</summary>
    InvalidManifest,
    /// <summary>The file changed during its stable read.</summary>
    UnstableRead,
}

/// <summary>Fail-closed result from one configured-folder catalog read.</summary>
/// <param name="Snapshot">The complete normalized catalog when present.</param>
/// <param name="Issue">The stable read issue.</param>
/// <param name="ContentIdentity">The exact validated wire identity when available.</param>
public sealed record UpdateCatalogLoadResult(
    UpdateCatalogSnapshot? Snapshot,
    UpdateCatalogLoadIssue Issue,
    UpdateCatalogContentIdentity? ContentIdentity = null)
{
    /// <summary>Gets whether a complete immutable catalog was published.</summary>
    public bool IsSuccess => Snapshot is not null && Issue == UpdateCatalogLoadIssue.None;
}

/// <summary>Exact wire identity of one validated Catalog publication.</summary>
public sealed record UpdateCatalogContentIdentity
{
    /// <summary>Creates a validated exact Catalog identity.</summary>
    public UpdateCatalogContentIdentity(int schemaVersion, string sha256)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(schemaVersion);
        ContractValidation.Reject(!ContractValidation.IsLowerSha256(sha256),
            "Catalog SHA-256 is invalid.", nameof(sha256));
        SchemaVersion = schemaVersion;
        Sha256 = sha256;
    }

    /// <summary>Gets the validated Catalog schema version.</summary>
    public int SchemaVersion { get; }

    /// <summary>Gets the lowercase SHA-256 of the exact Catalog bytes.</summary>
    public string Sha256 { get; }
}

/// <summary>Reads one immutable update-catalog snapshot from a configured root.</summary>
public interface IUpdateCatalogSource
{
    /// <summary>Loads and validates the configured source without recursive discovery.</summary>
    /// <param name="sourceRoot">Configured local or UNC folder.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A fail-closed catalog result.</returns>
    ValueTask<UpdateCatalogLoadResult> LoadAsync(
        string sourceRoot,
        CancellationToken cancellationToken);

    /// <summary>Loads one exact Catalog JSON file selected by a Registry publication.</summary>
    /// <param name="catalogPath">Normalized absolute Catalog JSON path.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A fail-closed Catalog result including exact wire identity.</returns>
    ValueTask<UpdateCatalogLoadResult> LoadCatalogAsync(
        string catalogPath,
        CancellationToken cancellationToken);
}

/// <summary>Creates update readers whose product decoders receive nonempty bytes and their lowercase SHA-256.</summary>
public static class UpdateSources
{
    private static readonly HttpClient _client = new(new HttpClientHandler
    {
        AllowAutoRedirect = false,
        UseCookies = false,
        AutomaticDecompression = DecompressionMethods.All,
    })
    {
        Timeout = Timeout.InfiniteTimeSpan,
    };

    /// <summary>Reads a named catalog under a root or one exact absolute path. Reparse points yield UnsafeSource.</summary>
    public static IUpdateCatalogSource Catalog(string fileName, int maximumBytes,
        Func<ReadOnlyMemory<byte>, string, UpdateCatalogLoadResult> decode)
    {
        ArgumentNullException.ThrowIfNull(decode);
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        return new CatalogSource(fileName, maximumBytes, decode);
    }

    // Tests observe the thread that inspects the configured paths.
    internal static IUpdateCatalogSource Catalog(string fileName, int maximumBytes,
        Func<ReadOnlyMemory<byte>, string, UpdateCatalogLoadResult> decode, Action inspecting) =>
        new CatalogSource(fileName, maximumBytes, decode, inspecting);

    /// <summary>Reads one absolute local or UNC registry path without crossing reparse points. Blank means NotConfigured.</summary>
    public static IUpdateSourceRegistry FileRegistry(string? path, int maximumBytes,
        Func<ReadOnlyMemory<byte>, string, UpdateSourceRegistrySnapshot> decode)
    {
        ArgumentNullException.ThrowIfNull(decode);
        return new Registry(path, maximumBytes, decode, null);
    }

    /// <summary>Reads up to maximumBytes over HTTPS within 45 seconds, including up to five safe redirects.</summary>
    /// <remarks>Blank means NotConfigured. User information and fragments are unsafe. HTTP 401, 403 and HTML require authentication.</remarks>
    public static IUpdateSourceRegistry HttpsRegistry(string? locator, int maximumBytes,
        Func<ReadOnlyMemory<byte>, string, UpdateSourceRegistrySnapshot> decode)
    {
        ArgumentNullException.ThrowIfNull(decode);
        return new Registry(locator, maximumBytes, decode, _client);
    }

    private static bool IsManifestError(Exception exception)
    {
        return exception is JsonException or FormatException or ArgumentException;
    }

    private sealed class CatalogSource(string fileName, int maximumBytes,
        Func<ReadOnlyMemory<byte>, string, UpdateCatalogLoadResult> decode, Action? inspecting = null) : IUpdateCatalogSource
    {
        public ValueTask<UpdateCatalogLoadResult> LoadAsync(string sourceRoot, CancellationToken cancellationToken)
        {
            return LoadAsync(sourceRoot, fileName, cancellationToken);
        }

        public ValueTask<UpdateCatalogLoadResult> LoadCatalogAsync(string catalogPath, CancellationToken cancellationToken)
        {
            return LoadAsync(catalogPath, null, cancellationToken);
        }

        private async ValueTask<UpdateCatalogLoadResult> LoadAsync(string path, string? name, CancellationToken token)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(path);
            // An unreachable share can block both the path checks and the open.
            await Task.CompletedTask.ConfigureAwait(ConfigureAwaitOptions.ForceYielding);
            inspecting?.Invoke();
            token.ThrowIfCancellationRequested();
            BoundedReadResult? read;
            try
            {
                if (name is not null) { path = RootedPathGuard.ResolveFileNameUnderRoot(name, path); }
                else if (!RepositoryPathSafety.TryNormalizeExactAbsolutePath(path, out _)) { return new(null, CatalogIssue.UnsafeSource); }
                if (Path.GetDirectoryName(path) is not { } parent) { return new(null, CatalogIssue.SourceMissing); }
                if (RepositoryPathSafety.HasReparseComponent(parent) || RepositoryPathSafety.IsReparsePoint(path))
                {
                    return new(null, CatalogIssue.UnsafeSource);
                }
                read = await BoundedStateFile.ReadFileAsync(path, maximumBytes, token).ConfigureAwait(false);
            }
            catch (UnauthorizedAccessException) { return new(null, CatalogIssue.PermissionDenied); }
            catch (IOException ex) when (ex is FileNotFoundException or DirectoryNotFoundException) { return new(null, CatalogIssue.SourceMissing); }
            catch (IOException) { return new(null, CatalogIssue.SourceUnavailable); }
            catch (Exception ex) when (ex is ArgumentException or NotSupportedException) { return new(null, CatalogIssue.UnsafeSource); }

            try
            {
                return read switch
                {
                    null => new(null, CatalogIssue.UnstableRead),
                    { Length: 0 } => new(null, CatalogIssue.InvalidManifest),
                    { Bytes: null } => new(null, CatalogIssue.CatalogTooLarge),
                    { } file => decode(file.Bytes!, Convert.ToHexStringLower(file.Sha256!)),
                };
            }
            catch (Exception ex) when (IsManifestError(ex)) { return new(null, CatalogIssue.InvalidManifest); }
        }
    }

    internal sealed class Registry(string? locator, int maximumBytes,
        Func<ReadOnlyMemory<byte>, string, UpdateSourceRegistrySnapshot> decode, HttpClient? client,
        TimeProvider? clock = null, Action? inspecting = null) : IUpdateSourceRegistry
    {
        public async ValueTask<UpdateSourceRegistryLoadResult> LoadAsync(CancellationToken cancellationToken)
        {
            // A file registry can be the first share contacted by a UI check.
            if (client is null)
            {
                await Task.CompletedTask.ConfigureAwait(ConfigureAwaitOptions.ForceYielding);
                inspecting?.Invoke();
            }
            cancellationToken.ThrowIfCancellationRequested();
            if (string.IsNullOrWhiteSpace(locator)) { return new(null, RegistryIssue.NotConfigured); }
            try
            {
                if (client is not null) { return await ReadHttpsAsync(client, locator, cancellationToken).ConfigureAwait(false); }
                if (!RepositoryPathSafety.TryNormalizeExactAbsolutePath(locator, out string path) ||
                    RepositoryPathSafety.HasReparseComponent(path))
                {
                    return new(null, RegistryIssue.UnsafeLocator);
                }
                BoundedReadResult? read = await BoundedStateFile.ReadFileAsync(path, maximumBytes, cancellationToken).ConfigureAwait(false);
                return read switch
                {
                    null => new(null, RegistryIssue.UnstableRead),
                    { Length: 0 } => new(null, RegistryIssue.InvalidManifest),
                    { Bytes: null } => new(null, RegistryIssue.RegistryTooLarge),
                    { } file => new(decode(file.Bytes!, Convert.ToHexStringLower(file.Sha256!)), RegistryIssue.None),
                };
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested) { return new(null, RegistryIssue.RegistryTimedOut); }
            catch (UnauthorizedAccessException) { return new(null, RegistryIssue.PermissionDenied); }
            catch (IOException ex) when (ex is FileNotFoundException or DirectoryNotFoundException) { return new(null, RegistryIssue.RegistryMissing); }
            catch (Exception ex) when (ex is IOException or HttpRequestException) { return new(null, RegistryIssue.RegistryUnavailable); }
            catch (Exception ex) when (IsManifestError(ex)) { return new(null, RegistryIssue.InvalidManifest); }
        }

        private async Task<UpdateSourceRegistryLoadResult> ReadHttpsAsync(HttpClient http, string address, CancellationToken token)
        {
            using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(45), clock ?? TimeProvider.System);
            using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(token, deadline.Token);
            _ = Uri.TryCreate(address, UriKind.Absolute, out Uri? uri);
            for (int hops = 0; ; hops++)
            {
                if (uri is null || uri.Scheme != Uri.UriSchemeHttps || uri.UserInfo.Length != 0 || uri.Fragment.Length != 0 ||
                    uri.HostNameType == UriHostNameType.Unknown)
                {
                    return new(null, RegistryIssue.UnsafeLocator);
                }
                using var request = new HttpRequestMessage(HttpMethod.Get, uri);
                request.Headers.Accept.ParseAdd("application/json");
                using HttpResponseMessage response = await http.SendAsync(
                    request, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false);
                if (response.StatusCode is HttpStatusCode.MovedPermanently or HttpStatusCode.Redirect or HttpStatusCode.SeeOther
                    or HttpStatusCode.TemporaryRedirect or HttpStatusCode.PermanentRedirect)
                {
                    if (hops == 5) { return new(null, RegistryIssue.RegistryUnavailable); }
                    _ = Uri.TryCreate(uri, response.Headers.Location, out uri);
                    continue;
                }
                if (response.StatusCode == HttpStatusCode.NotFound) { return new(null, RegistryIssue.RegistryMissing); }
                if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
                {
                    return new(null, RegistryIssue.AuthenticationRequired);
                }
                if (!response.IsSuccessStatusCode) { return new(null, RegistryIssue.RegistryUnavailable); }
                HttpContent content = response.Content;
                if (string.Equals(content.Headers.ContentType?.MediaType, "text/html", StringComparison.OrdinalIgnoreCase))
                {
                    return new(null, RegistryIssue.AuthenticationRequired);
                }
                if (content.Headers.ContentLength > maximumBytes) { return new(null, RegistryIssue.RegistryTooLarge); }
                await using Stream stream = await content.ReadAsStreamAsync(timeout.Token).ConfigureAwait(false);
                byte[] buffer = new byte[maximumBytes + 1];
                int count = await stream.ReadAtLeastAsync(buffer, buffer.Length, throwOnEndOfStream: false, timeout.Token).ConfigureAwait(false);
                if (count > maximumBytes) { return new(null, RegistryIssue.RegistryTooLarge); }
                if (count == 0) { return new(null, RegistryIssue.InvalidManifest); }
                ReadOnlyMemory<byte> bytes = buffer.AsMemory(0, count);
                return StartsWithHtml(bytes.Span) ? new(null, RegistryIssue.AuthenticationRequired)
                    : new(decode(bytes, InstalledPayloadProof.Hash(bytes.Span)), RegistryIssue.None);
            }
        }

        private static bool StartsWithHtml(ReadOnlySpan<byte> bytes)
        {
            if (bytes.StartsWith(Encoding.UTF8.Preamble)) { bytes = bytes[3..]; }
            bytes = bytes.TrimStart(" \t\r\n"u8);
            return (bytes.Length >= 5 && Ascii.EqualsIgnoreCase(bytes[..5], "<html"u8)) ||
                (bytes.Length >= 14 && Ascii.EqualsIgnoreCase(bytes[..14], "<!doctype html"u8));
        }
    }
}
