// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace Nvt.Core.RuntimeQuery;

/// <summary>Wire failure codes that Core writes for argument parsing and the generic page and exit commands.</summary>
/// <remarks>
/// The public constants in Nvt.Core.Avalonia take their values from here, so the two cannot drift.
/// PublicAPI.Shipped.txt pins those values, so a change here fails the Avalonia build.
/// </remarks>
internal static class RuntimeQueryFailureCodes
{
    /// <summary>A command argument is invalid or missing.</summary>
    internal const string InvalidArguments = "INVALID_ARGUMENTS";

    /// <summary>The supplied page is absent from the tool's list.</summary>
    internal const string UnknownPage = "UNKNOWN_PAGE";

    /// <summary>The tool needs a person to confirm. This differs from the router's CONFIRMATION_REQUIRED guard.</summary>
    internal const string UserConfirmationRequired = "USER_CONFIRMATION_REQUIRED";

    /// <summary>The tool rejected a page switch.</summary>
    internal const string PageRejected = "PAGE_REJECTED";

    /// <summary>The tool rejected closing.</summary>
    internal const string ExitRejected = "EXIT_REJECTED";
}
