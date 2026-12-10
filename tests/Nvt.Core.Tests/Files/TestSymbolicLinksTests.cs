// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Xunit;

namespace Nvt.Core.Tests.Files;

/// <summary>Checks that a refused symbolic link skips the test and that other faults still fail it.</summary>
public sealed class TestSymbolicLinksTests
{
    /// <summary>Each exception type that a refused link raises becomes a skip.</summary>
    [Theory]
    [InlineData("privilege")]
    [InlineData("access")]
    [InlineData("platform")]
    public void RefusedLinkSkipsTest(string refusal)
    {
        // 0x80070522 is Win32 error 1314 (ERROR_PRIVILEGE_NOT_HELD) as .NET reports it.
        Exception exception = refusal switch
        {
            "privilege" => new IOException("A required privilege is not held by the client.", unchecked((int)0x80070522)),
            "access" => new UnauthorizedAccessException("Access is denied."),
            _ => new PlatformNotSupportedException("Symbolic links are not supported."),
        };

        // Assert.Throws lets a skip escape, so the skip is caught directly.
        try
        {
            TestSymbolicLinks.CreateOrSkip(() => throw exception);
        }
        catch (Xunit.Sdk.SkipException skip)
        {
            Assert.Contains(exception.Message, skip.Message, StringComparison.Ordinal);
            return;
        }
        Assert.Fail("A refused symbolic link must skip the test.");
    }

    /// <summary>A fault that is not a refused link still fails the test, including other I/O faults.</summary>
    [Theory]
    [InlineData("setup")]
    [InlineData("io")]
    [InlineData("folder")]
    [InlineData("path")]
    public void OtherFaultFailsTest(string kind)
    {
        // 0x80070020 is Win32 error 32 (ERROR_SHARING_VIOLATION), an I/O fault that is not a refusal.
        Exception fault = kind switch
        {
            "setup" => new InvalidOperationException("Synthetic setup fault."),
            "io" => new IOException("The file is in use.", unchecked((int)0x80070020)),
            "folder" => new DirectoryNotFoundException("The link folder is missing."),
            _ => new PathTooLongException("The link path is too long."),
        };

        Assert.Same(fault, Assert.Throws(fault.GetType(), () =>
            TestSymbolicLinks.CreateOrSkip(() => throw fault)));
    }
}
