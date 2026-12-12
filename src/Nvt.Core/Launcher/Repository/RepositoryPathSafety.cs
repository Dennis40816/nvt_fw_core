// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Launcher.Contracts;
using Nvt.Core.Launcher.Persistence;

namespace Nvt.Core.Launcher.Repository;

/// <summary>Checks exact filesystem paths used by managed repositories and update sources.</summary>
public static class RepositoryPathSafety
{
    /// <summary>Accepts only fully qualified paths already in normalized form, excluding device and alternate stream paths.</summary>
    public static bool TryNormalizeExactAbsolutePath(string? value, out string normalized) =>
        Nvt.Core.Launcher.Transport.LifetimeStatePath.TryNormalizeExactAbsolutePath(value, out normalized);

    internal static StringComparer PathComparer => Nvt.Core.Launcher.Transport.LifetimeStatePath.PathComparer;

    /// <summary>Checks an existing entry and its ancestors for reparse points. Filesystem access errors propagate.</summary>
    public static bool HasReparseComponent(string path)
    {
        string? current = path;
        while (!string.IsNullOrEmpty(current))
        {
            if (IsReparsePoint(current))
            {
                return true;
            }
            current = Path.GetDirectoryName(current);
        }
        return false;
    }

    internal static bool TryResolveRelativeFile(string root, string relativePath, out string resolved)
    {
        resolved = string.Empty;
        try
        {
            string fullRoot = EnsureTrailingSeparator(Path.GetFullPath(root));
            string candidate = Path.GetFullPath(Path.Combine(fullRoot,
                relativePath.Replace('/', Path.DirectorySeparatorChar)));
            if (!candidate.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase) ||
                !File.Exists(candidate) || IsReparsePoint(candidate))
            {
                return false;
            }
            string? current = Path.GetDirectoryName(candidate);
            while (current is not null && !string.Equals(EnsureTrailingSeparator(Path.GetFullPath(current)),
                fullRoot, StringComparison.OrdinalIgnoreCase))
            {
                if (IsReparsePoint(current))
                {
                    return false;
                }
                current = Path.GetDirectoryName(current);
            }
            resolved = candidate;
            return current is not null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return false;
        }
    }

    internal static string GetExactVersionDirectory(string versionsRoot, ManagedAppVersion version)
    {
        string fullRoot = EnsureTrailingSeparator(Path.GetFullPath(versionsRoot));
        string target = Path.GetFullPath(Path.Combine(fullRoot, version.ToString()));
        return target.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase)
            ? target
            : throw new InvalidOperationException("Managed version target escaped the versions root.");
    }

    internal static bool IsSafeExistingDirectory(string path) => Directory.Exists(path) && !IsReparsePoint(path);

    internal static bool IsSafeOwnedTree(string root)
    {
        if (!IsSafeExistingDirectory(root))
        {
            return false;
        }
        try
        {
            return !Directory.EnumerateFileSystemEntries(root, "*", SearchOption.AllDirectories).Any(IsReparsePoint);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    internal static bool IsReparsePoint(string path) => (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;

    internal static ValueTask<byte[]?> ReadBoundedFileAsync(string path, int maximumBytes,
        CancellationToken cancellationToken) => BoundedStateFile.ReadAsync(path, maximumBytes, cancellationToken);

    internal static string ResolvePayloadPath(string root, string relativePath)
    {
        string fullRoot = EnsureTrailingSeparator(Path.GetFullPath(root));
        string path = Path.GetFullPath(Path.Combine(fullRoot, relativePath.Replace('/', Path.DirectorySeparatorChar)));
        return path.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase)
            ? path
            : throw new InvalidDataException("Payload path escaped the managed root.");
    }

    private static string EnsureTrailingSeparator(string path) =>
        Path.EndsInDirectorySeparator(path) ? path : path + Path.DirectorySeparatorChar;
}
