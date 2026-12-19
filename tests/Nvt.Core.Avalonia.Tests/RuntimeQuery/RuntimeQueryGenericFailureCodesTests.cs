// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Headless.XUnit;
using Nvt.Core.Avalonia.RuntimeQuery;
using Xunit;

namespace Nvt.Core.Avalonia.Tests.RuntimeQuery;

/// <summary>Locks the public failure codes to their wire spellings.</summary>
public sealed class RuntimeQueryGenericFailureCodesTests
{
    /// <summary>Callers can classify failures using the documented protocol strings.</summary>
    [AvaloniaTheory]
    [InlineData(RuntimeQueryGenericFailureCodes.NoMainWindow, "NO_MAIN_WINDOW")]
    [InlineData(RuntimeQueryGenericFailureCodes.UserConfirmationRequired, "USER_CONFIRMATION_REQUIRED")]
    [InlineData(RuntimeQueryGenericFailureCodes.PageRejected, "PAGE_REJECTED")]
    [InlineData(RuntimeQueryGenericFailureCodes.UnknownPage, "UNKNOWN_PAGE")]
    [InlineData(RuntimeQueryGenericFailureCodes.InvalidArguments, "INVALID_ARGUMENTS")]
    [InlineData(RuntimeQueryGenericFailureCodes.FileExists, "FILE_EXISTS")]
    [InlineData(RuntimeQueryGenericFailureCodes.CaptureUnavailable, "CAPTURE_UNAVAILABLE")]
    [InlineData(RuntimeQueryGenericFailureCodes.ExitRejected, "EXIT_REJECTED")]
    public void FailureCodePreservesWireSpelling(string code, string expected)
    {
        Assert.Equal(expected, code);
    }
}
