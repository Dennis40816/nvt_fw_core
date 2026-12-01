// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Text;
using Nvt.Core.Files;
using Xunit;
using TestFiles = Nvt.Core.TestSupport.TestFiles;
using TestWorkspace = Nvt.Core.TestSupport.TestWorkspace;

namespace Nvt.Core.Tests.Files;

/// <summary>Tests relative path confinement in the shared filesystem guard.</summary>
public sealed partial class RootedPathGuardTests
{
    /// <summary>Verifies a canonical relative path resolves to one existing file under the root.</summary>
    [Fact]
    public void ResolveExistingRelativeFileUnderRootReturnsConfinedFile()
    {
        using var workspace = TestWorkspace.Create();
        string expected = workspace.GetPath("profiles/profile.json");
        Directory.CreateDirectory(Path.GetDirectoryName(expected)!);
        TestFiles.WriteAllBytes(expected, Encoding.UTF8.GetBytes("{}"), FileShare.Read);

        string actual = RootedPathGuard.ResolveExistingRelativeFileUnderRoot(
            "profiles/profile.json",
            workspace.RootPath);

        Assert.Equal(Path.GetFullPath(expected), actual);
    }

    /// <summary>Verifies absolute, traversal, alternate-separator, ADS, and empty segments fail closed.</summary>
    [Theory]
    [InlineData("../outside.json")]
    [InlineData("profiles/../outside.json")]
    [InlineData("./profiles/profile.json")]
    [InlineData("profiles//profile.json")]
    [InlineData("profiles\\profile.json")]
    [InlineData("profiles/profile.json:stream")]
    [InlineData("/profiles/profile.json")]
    [InlineData("C:/profiles/profile.json")]
    public void ResolveExistingRelativeFileUnderRootRejectsPathSyntax(string relativePath)
    {
        using var workspace = TestWorkspace.Create();

        _ = Assert.Throws<ArgumentException>(() =>
            RootedPathGuard.ResolveExistingRelativeFileUnderRoot(relativePath, workspace.RootPath));
    }

    /// <summary>Verifies missing files and directories cannot masquerade as relative files.</summary>
    [Fact]
    public void ResolveExistingRelativeFileUnderRootRequiresFile()
    {
        using var workspace = TestWorkspace.Create();
        _ = Directory.CreateDirectory(workspace.GetPath("profiles/directory.json"));

        _ = Assert.Throws<FileNotFoundException>(() =>
            RootedPathGuard.ResolveExistingRelativeFileUnderRoot(
                "profiles/missing.json",
                workspace.RootPath));
        _ = Assert.Throws<FileNotFoundException>(() =>
            RootedPathGuard.ResolveExistingRelativeFileUnderRoot(
                "profiles/directory.json",
                workspace.RootPath));
    }

    /// <summary>Verifies the selected directory root must already exist and cannot be a file.</summary>
    [Fact]
    public void ResolveExistingRelativeFileUnderRootRequiresDirectoryRoot()
    {
        using var workspace = TestWorkspace.Create();
        string fileRoot = workspace.GetPath("root.bin");
        Directory.CreateDirectory(Path.GetDirectoryName(fileRoot)!);
        TestFiles.WriteAllBytes(fileRoot, [], FileShare.Read);

        _ = Assert.Throws<DirectoryNotFoundException>(() =>
            RootedPathGuard.ResolveExistingRelativeFileUnderRoot(
                "profiles/profile.json",
                workspace.GetPath("missing")));
        _ = Assert.Throws<DirectoryNotFoundException>(() =>
            RootedPathGuard.ResolveExistingRelativeFileUnderRoot(
                "profiles/profile.json",
                fileRoot));
    }
}
