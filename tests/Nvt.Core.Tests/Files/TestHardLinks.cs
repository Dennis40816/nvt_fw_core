// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Formats.Tar;

namespace Nvt.Core.Tests.Files;

/// <summary>Creates hard links inside a Files test workspace.</summary>
internal static class TestHardLinks
{
    internal static string CreateHardLink(this TestWorkspace workspace, string name, string targetName)
    {
        // The framework tar extractor creates native hard links on both Windows and Unix.
        using var archive = new MemoryStream();
        using (var writer = new TarWriter(archive, leaveOpen: true))
        {
            writer.WriteEntry(new PaxTarEntry(TarEntryType.HardLink, name) { LinkName = targetName });
        }

        archive.Position = 0;
        TarFile.ExtractToDirectory(archive, workspace.Root, overwriteFiles: false);
        return workspace.PathFor(name);
    }
}
