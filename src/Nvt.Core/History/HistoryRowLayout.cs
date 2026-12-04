// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace Nvt.Core.History;

/// <summary>Describes connections at a row's node and at its top and bottom edges.</summary>
public sealed class HistoryRowLayout
{
    internal HistoryRowLayout(int lane, bool up, bool down, int[] passingLanes, int[] joiningLanes)
    {
        Lane = lane;
        Up = up;
        Down = down;
        PassingLanes = Array.AsReadOnly(passingLanes);
        JoiningLanes = Array.AsReadOnly(joiningLanes);
    }

    /// <summary>Gets the zero-based node column.</summary>
    public int Lane { get; }

    /// <summary>Gets whether this lane connects the top edge to the node.</summary>
    public bool Up { get; }

    /// <summary>Gets whether this lane connects the node to the bottom edge.</summary>
    public bool Down { get; }

    /// <summary>Gets lanes connecting the top edge directly to the bottom edge.</summary>
    public IReadOnlyList<int> PassingLanes { get; }

    /// <summary>Gets child lanes connecting the top edge to this node, excluding its own lane.</summary>
    public IReadOnlyList<int> JoiningLanes { get; }
}
