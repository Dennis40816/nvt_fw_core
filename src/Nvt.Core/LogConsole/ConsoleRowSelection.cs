// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;

namespace Nvt.Core.LogConsole;

internal static class ConsoleRowSelection
{
    internal static bool Contains(ConsoleRow row, ConsoleViewState state) => Contains(row, state.Selection);

    internal static bool Contains(ConsoleRow row, ImmutableHashSet<long> selection)
        => row.MemberSequences.Any(selection.Contains);

    internal static (ImmutableHashSet<long> Selection, long Anchor) Select(ImmutableArray<ConsoleRow> rows,
        ConsoleRow row, ImmutableHashSet<long> selection, long anchor, ConsoleSelectionAction action,
        Func<long, int> findEntry)
    {
        if (action == ConsoleSelectionAction.Range)
        {
            var end = rows.IndexOf(row);
            var start = findEntry(anchor);
            if (start < 0) { start = end; anchor = row.MemberSequences[0]; }
            return (rows.Skip(Math.Min(start, end)).Take(Math.Abs(end - start) + 1)
                .SelectMany(item => item.MemberSequences).ToImmutableHashSet(), anchor);
        }
        return (action switch
        {
            ConsoleSelectionAction.Preserve => selection,
            ConsoleSelectionAction.Add => selection.Union(row.MemberSequences),
            ConsoleSelectionAction.Remove => selection.Except(row.MemberSequences),
            ConsoleSelectionAction.Toggle => Contains(row, selection)
                ? selection.Except(row.MemberSequences) : selection.Union(row.MemberSequences),
            _ => row.MemberSequences.ToImmutableHashSet(),
        }, anchor);
    }

    internal static int FindEntry(ImmutableArray<ConsoleRow> rows, long entry)
    {
        for (var index = 0; index < rows.Length; index++)
            if (rows[index].MemberSequences.Contains(entry)) return index;
        return -1;
    }

    internal static ImmutableHashSet<ConsoleRowId> Expand(ImmutableHashSet<ConsoleRowId> expanded,
        ConsoleRowId id, bool toggle, bool? requested)
        => (toggle ? !expanded.Contains(id) : requested) switch
        {
            true => expanded.Add(id),
            false => expanded.Remove(id),
            _ => expanded,
        };
}

internal enum ConsoleSelectionAction { Replace, Add, Remove, Preserve, Range, Toggle }
