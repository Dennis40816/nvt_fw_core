// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.ObjectModel;
using System.IO.Compression;
using System.Security.Cryptography;
using Nvt.Core.Launcher.Contracts;

namespace Nvt.Core.Launcher.Verification;

// Closed verification facts and a live ZIP reader for internal extraction consumers.
// Disposal releases the reader but leaves the caller's held package stream open.
internal sealed class ManagedPackagePlan : IDisposable
{
    private readonly ZipArchive _archive;
    private readonly ReadOnlyDictionary<string, ZipArchiveEntry> _entries;
    private readonly byte[] _manifestBytes;
    private readonly byte[] _checksumBytes;
    private readonly PackageVerificationLimits _limits;
    private bool _disposed;

    internal ManagedPackagePlan(ZipArchive archive, PackageManifest manifest,
        Dictionary<string, ZipArchiveEntry> entries, byte[] manifestBytes, byte[] checksumBytes,
        int implicitDirectoryCount, long expandedBytes, PackageVerificationLimits limits,
        VerifiedUpdateCandidate candidate, ManagedLauncherIdentity? launcher)
    {
        _archive = archive;
        Manifest = manifest;
        _entries = new ReadOnlyDictionary<string, ZipArchiveEntry>(entries);
        _manifestBytes = manifestBytes;
        _checksumBytes = checksumBytes;
        _limits = limits;
        ImplicitDirectoryCount = implicitDirectoryCount;
        ExpandedBytes = expandedBytes;
        Candidate = candidate;
        LauncherIdentity = launcher;
        MemberPaths = Array.AsReadOnly(entries.Keys.ToArray());
    }

    internal PackageManifest Manifest { get; }
    internal IReadOnlyCollection<string> MemberPaths { get; }
    internal ReadOnlyMemory<byte> ManifestBytes => _manifestBytes;
    internal ReadOnlyMemory<byte> ChecksumBytes => _checksumBytes;
    internal VerifiedUpdateCandidate Candidate { get; }
    internal ManagedLauncherIdentity? LauncherIdentity { get; }
    internal bool HasSupportedManagedLauncher => LauncherIdentity is not null;
    internal int FileCount => _entries.Count;
    internal int ImplicitDirectoryCount { get; }
    internal long ExpandedBytes { get; }
    internal long MaximumInstalledFiles => (long)_limits.MaximumArchiveEntries + 1;
    internal long InstalledFileCount => (long)FileCount + 1;
    internal int MaximumInstalledDirectories => _limits.MaximumInstalledDirectories;

    internal bool AdmitsAdmissionLength(long length) => length >= 1 && length <= _limits.MaximumAdmissionBytes;
    internal bool AdmitsInstalledFileCount(long count) => count >= 0 && count <= MaximumInstalledFiles;

    internal async ValueTask ExtractAsync(Func<string, Stream> createDestination,
        CancellationToken cancellationToken, Action<long, long>? progress = null)
    {
        ArgumentNullException.ThrowIfNull(createDestination);
        ObjectDisposedException.ThrowIf(_disposed, this);
        var budget = new ExpandedByteBudget(_limits.MaximumExpandedBytes);
        long extractedBytes = 0;
        progress?.Invoke(0, ExpandedBytes);
        var expectedFiles = Manifest.Files.ToDictionary(file => file.Path, StringComparer.OrdinalIgnoreCase);
        foreach ((string relativePath, ZipArchiveEntry entry) in _entries)
        {
            cancellationToken.ThrowIfCancellationRequested();
            long expectedLength;
            string expectedHash;
            if (relativePath.Equals(ManagedPackageVerifier.ManifestFileName, StringComparison.OrdinalIgnoreCase))
            {
                expectedLength = _manifestBytes.LongLength;
                expectedHash = Convert.ToHexString(SHA256.HashData(_manifestBytes)).ToLowerInvariant();
            }
            else if (relativePath.Equals(ManagedPackageVerifier.ChecksumFileName, StringComparison.OrdinalIgnoreCase))
            {
                expectedLength = _checksumBytes.LongLength;
                expectedHash = Convert.ToHexString(SHA256.HashData(_checksumBytes)).ToLowerInvariant();
            }
            else if (expectedFiles.TryGetValue(relativePath, out PackageFile? expected))
            {
                expectedLength = expected.Size;
                expectedHash = expected.Sha256;
            }
            else
            {
                throw new InvalidDataException("Archive entry is absent from the admitted manifest.");
            }
            await using Stream source = entry.Open();
            await using Stream destination = createDestination(relativePath);
            BoundedArchiveReadResult extracted = await BoundedArchiveReader.CopyAndHashAsync(
                source, expectedLength, budget, destination, cancellationToken, bytes =>
                {
                    extractedBytes = checked(extractedBytes + bytes);
                    progress?.Invoke(extractedBytes, ExpandedBytes);
                }).ConfigureAwait(false);
            if (!extracted.IsSuccess || !string.Equals(extracted.Sha256, expectedHash, StringComparison.Ordinal))
            {
                throw new InvalidDataException("Archive content changed after admission.");
            }
        }
    }

    public void Dispose()
    {
        if (!_disposed)
        {
            _disposed = true;
            _archive.Dispose();
        }
    }
}

internal sealed record ManagedPackagePlanResult(ManagedPackagePlan? Plan, ManagedVersionInstallIssue Issue)
{
    internal bool IsSuccess => Plan is not null && Issue == ManagedVersionInstallIssue.None;
}
