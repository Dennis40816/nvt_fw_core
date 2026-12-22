// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace Nvt.Core.History;

/// <summary>Assigns stable lanes to a newest-first history without merges.</summary>
public static class HistoryLayout
{
    /// <summary>Creates an immutable row layout. Missing parents continue through the bottom edge.</summary>
    /// <exception cref="ArgumentException">An identifier is empty or duplicated, or a parent is not older.</exception>
    public static IReadOnlyList<HistoryRowLayout> Create(IReadOnlyList<HistoryNode> nodes)
    {
        ArgumentNullException.ThrowIfNull(nodes);
        Validate(nodes);
        var lanes = new List<string?>();
        var rows = new HistoryRowLayout[nodes.Count];
        for (int index = 0; index < nodes.Count; index++)
        {
            HistoryNode node = nodes[index];
            int[] incoming = Enumerable.Range(0, lanes.Count)
                .Where(column => string.Equals(lanes[column], node.Id, StringComparison.Ordinal)).ToArray();
            int lane = incoming.Length > 0 ? incoming[0] : lanes.IndexOf(null);
            if (lane < 0)
            {
                lane = lanes.Count;
                lanes.Add(null);
            }

            int[] passing = Enumerable.Range(0, lanes.Count)
                .Where(column => lanes[column] is not null && !incoming.Contains(column)).ToArray();
            rows[index] = new HistoryRowLayout(lane, incoming.Length > 0, node.ParentId is not null,
                passing, incoming.Skip(1).ToArray());
            foreach (int childLane in incoming) lanes[childLane] = null;
            lanes[lane] = node.ParentId;
        }

        return Array.AsReadOnly(rows);
    }

    private static void Validate(IReadOnlyList<HistoryNode> nodes)
    {
        var positions = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int index = 0; index < nodes.Count; index++)
        {
            HistoryNode node = nodes[index];
            if (node is null || string.IsNullOrWhiteSpace(node.Id) ||
                node.ParentId is not null && string.IsNullOrWhiteSpace(node.ParentId) ||
                !positions.TryAdd(node.Id, index))
            {
                throw new ArgumentException("History identifiers must be nonempty and unique.", nameof(nodes));
            }
        }

        for (int index = 0; index < nodes.Count; index++)
        {
            if (nodes[index].ParentId is { } parent && positions.TryGetValue(parent, out int parentIndex) && parentIndex <= index)
            {
                throw new ArgumentException("A parent must be older than its child.", nameof(nodes));
            }
        }
    }
}
