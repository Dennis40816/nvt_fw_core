// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace Nvt.Core.Hosting;

/// <summary>Classifies a caller-supplied assembly informational version.</summary>
public static class AppBuildChannel
{
    /// <summary>Returns whether the version is unknown or has a pre-release suffix.</summary>
    /// <param name="informationalVersion">The host version; null or blank means development.</param>
    /// <returns>True for development; false for a version without a pre-release suffix.</returns>
    /// <remarks>Build metadata starting with '+' is ignored. No assembly is inspected by Core.</remarks>
    public static bool IsDevelopmentVersion(string? informationalVersion)
    {
        if (string.IsNullOrWhiteSpace(informationalVersion))
            return true;

        int metadataStart = informationalVersion.IndexOf('+', StringComparison.Ordinal);
        string version = metadataStart < 0 ? informationalVersion : informationalVersion[..metadataStart];
        return version.Contains('-', StringComparison.Ordinal);
    }
}
