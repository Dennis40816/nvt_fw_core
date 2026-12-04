// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace Nvt.Core.History;

/// <summary>Identifies a node and its optional older parent.</summary>
public sealed class HistoryNode(string id, string? parentId = null)
{
    /// <summary>Gets the case-sensitive node identifier.</summary>
    public string Id { get; } = id;

    /// <summary>Gets the older parent identifier, or null for a root.</summary>
    public string? ParentId { get; } = parentId;
}
