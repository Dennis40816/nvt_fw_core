// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Xunit;

namespace Nvt.Core.Avalonia.Tests;

internal static class RepositoryFiles
{
    internal static DirectoryInfo FindRootContaining(string relativePath)
    {
        DirectoryInfo? root = new(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, relativePath)))
        {
            root = root.Parent;
        }

        Assert.NotNull(root);
        return root;
    }
}
