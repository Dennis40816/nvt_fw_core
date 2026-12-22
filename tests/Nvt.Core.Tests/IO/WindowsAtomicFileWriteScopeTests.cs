// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.ComponentModel;
using Nvt.Core.IO;
using Xunit;

namespace Nvt.Core.Tests.IO;

/// <summary>Windows anchor failures retain the NTSTATUS and distinguish redirected paths.</summary>
public sealed class WindowsAtomicFileWriteScopeTests
{
    /// <summary>Only STATUS_REPARSE_POINT_ENCOUNTERED maps to the stable redirect HRESULT.</summary>
    [Theory]
    [InlineData(unchecked((int)0xC000050B), unchecked((int)0x8007112B))]
    [InlineData(unchecked((int)0xC0000022), unchecked((int)0x80131620))]
    public void AnchorStatusPreservesTheDiagnosticAndClassifiesOnlyReparse(int status, int expectedHResult)
    {
        IOException failure = WindowsAtomicFileWriteScope.AnchorFailureForStatus(status);

        Assert.Equal(expectedHResult, failure.HResult);
        Assert.Contains($"NTSTATUS 0x{status:X8}", failure.Message, StringComparison.Ordinal);
    }

    /// <summary>A native anchor error keeps the stable HRESULT and carries the typed native cause.</summary>
    [Theory]
    [InlineData(unchecked((int)0xC0000022), 5)]
    [InlineData(unchecked((int)0xC000007F), 112)]
    [InlineData(unchecked((int)0xC0000106), 206)]
    public void AnchorCarriesTheNativeCauseWithoutChangingTheHResult(int status, int expectedNative)
    {
        IOException failure = WindowsAtomicFileWriteScope.AnchorFailureForStatus(status);

        Assert.Equal(unchecked((int)0x80131620), failure.HResult);
        Assert.Equal(expectedNative, Assert.IsType<Win32Exception>(failure.InnerException).NativeErrorCode);
    }
}
