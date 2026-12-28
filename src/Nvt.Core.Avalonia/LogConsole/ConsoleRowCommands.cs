// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Windows.Input;
using Nvt.Core.LogConsole;

namespace Nvt.Core.Avalonia.LogConsole;

internal enum ConsoleRowAction { CopyMessage, CopyRow, CopySource, Toggle, FilterSource, FilterLevel, OpenLink }

internal readonly record struct ConsoleRowReason(string? Key, string? AdapterText = null)
{
    internal string Format(ConsoleListView view)
    {
        return AdapterText ?? ConsoleListText.Format(view, "Nvt.Console.List.Menu." + Key);
    }
}

// UI-thread-only command lifetime. Commands retain identities, never borrowed content.
internal sealed class ConsoleRowCommands
{
    private Lifetime? _lifetime;
    private readonly List<WeakReference<ConsoleCopySelectionCommand>> _commands = [];
    internal ConsoleRowCommands(ConsoleController controller, Action<IEnumerable<Action>> publish)
    {
        _lifetime = new(controller, publish);
        CopySelection = CreateCommand(CanCopySelection, () => CopySelected());
    }
    internal ICommand CopySelection { get; }
    internal ConsoleCopySelectionCommand Create(ConsoleRowAction action, ConsoleRowId id, LinkTarget? target = null, Action? toggle = null)
        => CreateCommand(() => Reason(action, id, target) is null, () => Execute(action, id, target, toggle));

    private ConsoleCopySelectionCommand CreateCommand(Func<bool> canExecute, Action execute)
    {
        var command = new ConsoleCopySelectionCommand(canExecute, execute, _lifetime?.Publish ?? Deliver);
        _commands.RemoveAll(reference => !reference.TryGetTarget(out _));
        _commands.Add(new(command));
        if (_lifetime is null) command.Release();
        return command;
    }
    private static void Deliver(IEnumerable<Action> notifications)
    {
        foreach (var notification in notifications) notification();
    }

    private bool CanCopySelection()
    {
        if (_lifetime is not { Controller: var controller } || controller.Clipboard is null
            || !controller.IsPublishedStateCurrent) return false;
        return controller.Projection.Rows.Any(row => ConsoleRowSelection.Contains(row, controller.ViewState));
    }

    internal long SelectionIdReads { get; private set; }

    private ConsoleRowId SelectionId(ConsoleRow row)
    {
        SelectionIdReads++;
        return row.Id;
    }

    private bool CopySelected()
    {
        if (_lifetime is not { Controller: var controller } || controller.Clipboard is null) return false;
        var version = controller.CommandStateVersion;
        using var projection = controller.CaptureCommandProjection();
        if (projection is null) return false;
        var rows = projection.Rows.Where(row => ConsoleRowSelection.Contains(row, controller.ViewState)).ToArray();
        if (rows.Length == 0) return false;
        var text = ConsoleCopyText.Rows(rows, controller.ExportOptions);
        using var current = controller.CaptureCommandProjection();
        if (current is null) return false;
        Dictionary<ConsoleRowId, ConsoleRow> byId = current.Rows.ToDictionary(SelectionId);
        if (!rows.All(row => byId.TryGetValue(SelectionId(row), out ConsoleRow? item)
            && item.MemberSequences.SequenceEqual(row.MemberSequences)
            && ConsoleRowSelection.Contains(item, controller.ViewState))
            || !controller.IsCommandStateCurrent(version, projection)) return false;
        controller.Clipboard.SetText(text);
        return true;
    }

    internal ConsoleRowReason? Reason(ConsoleRowAction action, ConsoleRowId id, LinkTarget? target = null)
    {
        if (_lifetime is not { Controller: var controller } || !controller.IsActive) return new("ControllerDisposed");
        var version = controller.CommandStateVersion;
        if (!controller.IsPublishedStateCurrent) return new("StateChanged");
        ConsoleRowReason? reason = Reason(controller, action, controller.Projection.Rows.FirstOrDefault(row => row.Id == id), target, controller.GetLinks);
        // Content readers and app adapters ran above. Availability is the published state, so only a change of the
        // state while they ran, or a shutdown, cancels the answer; Execute validates against a fresh capture.
        return controller.CommandStateVersion == version && controller.IsPublishedStateCurrent ? reason : new("StateChanged");
    }

    internal ConsoleRowReason? LinkReason(LinkTarget target)
    {
        return _lifetime?.Controller switch
        {
            null => new("ControllerDisposed"),
            { LinkOpener: null } => new("LinkOpeningUnavailable"),
            { LinkOpener: { } opener } => opener.GetUnavailableReason(target) is { } text ? new(null, text) : null,
        };
    }

    private ConsoleRowReason? Reason(ConsoleController controller, ConsoleRowAction action, ConsoleRow? row, LinkTarget? target,
        Func<ConsoleRow, ConsoleLinkIndex> getLinks)
    {
        if (row is null) return new("RowNotVisible");
        if (action == ConsoleRowAction.OpenLink && target is not null
            && !(row.LinkSpans ?? getLinks(row).Spans).Any(link => link.Target == target))
            return new("LinkRemoved");
        return action switch
        {
            ConsoleRowAction.CopyMessage or ConsoleRowAction.CopyRow or ConsoleRowAction.CopySource
                => controller.Clipboard is null ? new("ClipboardUnavailable") : null,
            ConsoleRowAction.OpenLink => target is null ? new("NoLink") : LinkReason(target),
            _ => null,
        };
    }

    private bool Execute(ConsoleRowAction action, ConsoleRowId id, LinkTarget? target, Action? toggle)
    {
        if (_lifetime is not { Controller: var controller }) return false;
        var version = controller.CommandStateVersion;
        using var projection = controller.CaptureCommandProjection();
        var row = projection?.Rows.FirstOrDefault(row => row.Id == id);
        if (Reason(controller, action, row, target, controller.GetCommandLinks) is not null || row is null
            || !controller.IsCommandStateCurrent(version, projection!)) return false;
        switch (action)
        {
            case ConsoleRowAction.CopyMessage:
            case ConsoleRowAction.CopyRow:
            case ConsoleRowAction.CopySource: return Copy(controller, action, row, version, projection!);
            case ConsoleRowAction.Toggle: toggle?.Invoke(); break;
            case ConsoleRowAction.FilterSource: controller.SetSelectedSources([row.SourceId]); break;
            case ConsoleRowAction.FilterLevel: controller.FilterByLevel(row.Level); break;
            case ConsoleRowAction.OpenLink: controller.LinkOpener!.Open(target!); break;
        }
        return true;
    }

    private static bool Copy(ConsoleController controller, ConsoleRowAction action, ConsoleRow row, long version, ConsoleProjection projection)
    {
        var text = action switch
        {
            ConsoleRowAction.CopyMessage => ConsoleCopyText.Message(row),
            ConsoleRowAction.CopyRow => ConsoleCopyText.Rows([row], controller.ExportOptions),
            _ => ConsoleCopyText.Source(row),
        };
        // Content readers can reenter Clear or filtering. Validate at delivery, after all formatting.
        using var current = controller.CaptureCommandProjection();
        if (current is null || !current.Rows.Any(item => item.Id == row.Id)
            || !controller.IsCommandStateCurrent(version, projection)) return false;
        controller.Clipboard!.SetText(text);
        return true;
    }

    internal void Release()
    {
        _lifetime = null;
        foreach (var reference in _commands)
            if (reference.TryGetTarget(out var command)) command.Release();
        _commands.Clear();
    }
    private sealed record Lifetime(ConsoleController Controller, Action<IEnumerable<Action>> Publish);
}
