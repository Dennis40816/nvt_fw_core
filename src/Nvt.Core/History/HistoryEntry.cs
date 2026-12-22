// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace Nvt.Core.History;

/// <summary>Supplies host-formatted history content.</summary>
public sealed class HistoryEntry(string id, string? parentId, string title, string meta, object? details)
{
    /// <summary>Gets the node identifier.</summary>
    public string Id => Node.Id;
    /// <summary>Gets the older parent identifier.</summary>
    public string? ParentId => Node.ParentId;
    /// <summary>Gets the header title.</summary>
    public string Title { get; } = title;
    /// <summary>Gets short text already formatted by the host.</summary>
    public string Meta { get; } = meta;
    /// <summary>Gets the content passed to the host details template.</summary>
    public object? Details { get; } = details;

    internal HistoryNode Node { get; } = new(id, parentId);
}
