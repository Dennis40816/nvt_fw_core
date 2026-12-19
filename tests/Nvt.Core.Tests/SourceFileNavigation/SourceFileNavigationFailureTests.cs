// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.SourceFileNavigation;
using Nvt.Core.TestSupport;
using Xunit;

namespace Nvt.Core.Tests.SourceFileNavigation;

public sealed class SourceFileNavigationFailureTests
{
    [Fact]
    public void MissingEditorReturnsFailureWithAnError()
    {
        using var workspace = TestWorkspace.Create();
        string executable = workspace.GetPath("missing editor.exe");

        bool opened = SourceFileNavigator.TryStart(executable, ["source file.cs:37:1"], out string? error);

        Assert.False(opened);
        Assert.False(string.IsNullOrWhiteSpace(error));
    }
}
