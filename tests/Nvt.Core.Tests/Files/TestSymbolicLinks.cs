// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Xunit;

namespace Nvt.Core.Tests.Files;

/// <summary>Creates symbolic links for tests and skips the test when the host refuses them.</summary>
internal static class TestSymbolicLinks
{
    private const int ErrorPrivilegeNotHeld = 1314;

    internal static void CreateFileOrSkip(string link, string target) =>
        CreateOrSkip(() => File.CreateSymbolicLink(link, target));

    internal static void CreateDirectoryOrSkip(string link, string target) =>
        CreateOrSkip(() => Directory.CreateSymbolicLink(link, target));

    /// <summary>Runs one link creation and turns a refusal into a skip.</summary>
    internal static void CreateOrSkip(Func<FileSystemInfo> create)
    {
        // Without the symbolic-link privilege, Windows returns error 1314, which .NET raises as IOException.
        // Other hosts refuse with UnauthorizedAccessException or PlatformNotSupportedException.
        // Any other IOException (missing folder, long path, sharing fault) is a broken setup, so the test fails.
        try
        {
            _ = create();
        }
        catch (Exception exception) when (exception is UnauthorizedAccessException or PlatformNotSupportedException ||
            (exception is IOException && (exception.HResult & 0xFFFF) == ErrorPrivilegeNotHeld))
        {
            Assert.Skip($"Symbolic links are unavailable here ({exception.GetType().Name}): {exception.Message}");
        }
    }
}
