// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace Nvt.Core.RuntimeQuery;

/// <summary>The tool's synchronous decision for page switching or exit.</summary>
public enum RuntimeQueryCommandDecision
{
    /// <summary>The tool accepted the action.</summary>
    Accepted = 0,
    /// <summary>The tool needs confirmation and performed no action.</summary>
    NeedsConfirmation = 1,
    /// <summary>The tool rejected the action.</summary>
    Rejected = 2
}
