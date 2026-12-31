// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Nvt.Core.Avalonia.Icons;
using Nvt.Core.Avalonia.LogConsole;
using Nvt.Core.LogConsole;
using Xunit;

namespace Nvt.Core.Avalonia.Tests.LogConsole;

public sealed class ConsoleRowInteractionTests
{
    [AvaloniaFact]
    public void ControlClickOpensTheScannedUrlTarget()
    {
        using var scene = new ConsoleInteractionScene();
        scene.Click(1, RawInputModifiers.Control);
        Assert.Equal(new LinkTarget(LinkKind.Url, "https://example.test/1"), Assert.Single(scene.Adapters.Opened));
    }

    [AvaloniaFact]
    public void ControlClickPreservesFileLineAndColumn()
    {
        using var scene = new ConsoleInteractionScene(message: "C:\\Synthetic\\source.cs(142,18)");
        scene.Click(1, RawInputModifiers.Control);
        Assert.Equal(new LinkTarget(LinkKind.File, "C:\\Synthetic\\source.cs", 142, 18), Assert.Single(scene.Adapters.Opened));
    }

    [AvaloniaFact]
    public void RightClickOpensTheRowMenu()
    {
        using var scene = new ConsoleInteractionScene();
        var point = scene.MessagePoint(1);
        scene.Window.MouseDown(point, MouseButton.Right);
        scene.Window.MouseUp(point, MouseButton.Right);
        ConsoleInteractionWindow.Pump(scene.Window);
        Assert.True(scene.View.RowInteraction!.OpenMenu?.IsOpen);
    }

    [AvaloniaFact]
    public void MultipleLinksOfferAKeyboardChoiceMenu()
    {
        using var scene = new ConsoleInteractionScene(message: "https://a.test/ https://b.test/");
        scene.Key(Key.Enter, RawInputModifiers.Control);
        Assert.Equal(2, scene.View.RowInteraction!.OpenMenu!.Items.Count);
        Assert.Empty(scene.Adapters.Opened);
    }

    [AvaloniaFact]
    public void KeyboardFocusUsesTheCoreFocusAdorner()
    {
        using var scene = new ConsoleInteractionScene();
        scene.Key(Key.Down);
        Assert.True(scene.Row(2).IsFocused);
        Assert.NotNull(scene.Row(2).FocusAdorner);
    }

    [AvaloniaFact]
    public void PointerFocusDoesNotShowTheKeyboardRing()
    {
        using var scene = new ConsoleInteractionScene();
        scene.Click(1);
        Assert.True(scene.Row(1).IsFocused);
        Assert.Null(scene.Row(1).FocusAdorner);
    }

    [AvaloniaFact]
    public void HoverShowsTheLinkTarget()
    {
        using var scene = new ConsoleInteractionScene();
        scene.Window.MouseMove(scene.MessagePoint(1));
        ToolTip.SetIsOpen(scene.Row(1).MessageText, true);
        ConsoleInteractionWindow.Pump(scene.Window);
        Assert.Equal("https://example.test/1", scene.Row(1).MessageText.HoveredTarget?.Path);
        Assert.Equal("https://example.test/1", ToolTip.GetTip(scene.Row(1).MessageText));
    }

    [AvaloniaFact]
    public void UnavailableLinkCannotActivate()
    {
        using var scene = new ConsoleInteractionScene();
        scene.Adapters.UnavailableReason = "File is unavailable";
        scene.Click(1, RawInputModifiers.Control);
        Assert.Empty(scene.Adapters.Opened);
    }

    [AvaloniaFact]
    public void LinkDragCancelsActivation()
    {
        using var scene = new ConsoleInteractionScene();
        var point = scene.MessagePoint(1);
        scene.Window.MouseDown(point, MouseButton.Left, RawInputModifiers.Control);
        scene.Window.MouseMove(point + new Vector(8, 0), RawInputModifiers.Control);
        scene.Window.MouseUp(point, MouseButton.Left, RawInputModifiers.Control);
        Assert.Empty(scene.Adapters.Opened);
    }

    [AvaloniaFact]
    public void LinkReleaseOnAnotherTargetCannotActivate()
    {
        using var scene = new ConsoleInteractionScene(message: "https://a.test/ https://b.test/");
        var point = scene.MessagePoint(1);
        scene.Window.MouseDown(point, MouseButton.Left, RawInputModifiers.Control);
        scene.Window.MouseUp(scene.MessagePoint(1, 160), MouseButton.Left, RawInputModifiers.Control);
        Assert.Empty(scene.Adapters.Opened);
    }

    [AvaloniaFact]
    public void ControlEnterOpensTheUniqueLink()
    {
        using var scene = new ConsoleInteractionScene();
        scene.Key(Key.Enter, RawInputModifiers.Control);
        Assert.Single(scene.Adapters.Opened);
    }

    [AvaloniaFact]
    public void ContextMenuContainsTheRowCommands()
    {
        using var scene = new ConsoleInteractionScene();
        var menu = ConsoleMenuBuilder.Row(scene.View, scene.Controller.Projection.Rows[0], null);
        Assert.Equal(["Copy message", "Copy row", "Copy source", "Expand", "Filter by this source", "Filter by this level", "Open link"],
            menu.Items.OfType<MenuItem>().Select(item => item.Header).ToArray());
    }

    [AvaloniaFact]
    public void DisabledMenuItemExplainsItsReason()
    {
        using var scene = new ConsoleInteractionScene(clipboard: false);
        scene.View.RowInteraction!.ShowMenu(scene.Controller.Projection.Rows[0], null);
        ConsoleInteractionWindow.Pump(scene.Window);
        var menu = scene.View.RowInteraction.OpenMenu!;
        var item = menu.Items.OfType<MenuItem>().First();
        ToolTip.SetIsOpen(item, true);
        ConsoleInteractionWindow.Pump(scene.Window);
        Assert.False(item.IsEnabled);
        Assert.Equal("Clipboard is unavailable", ToolTip.GetTip(item));
        Assert.True(ToolTip.GetShowOnDisabled(item));
    }

    [AvaloniaFact]
    public void DisabledOpenLinkUsesTheHostLabelAndExplanation()
    {
        const string label = "\u958B\u555F\u9023\u7D50";
        const string explanation = "\u6B64\u5217\u6C92\u6709\u9023\u7D50";
        using var scene = new ConsoleInteractionScene(message: "Build complete");
        scene.View.Resources["Nvt.Console.List.Menu.OpenLink"] = label;
        scene.View.Resources["Nvt.Console.List.Menu.NoLink"] = explanation;

        scene.Key(Key.Apps);

        MenuFlyout menu = Assert.IsType<MenuFlyout>(scene.View.RowInteraction!.OpenMenu);
        Assert.True(menu.IsOpen);
        MenuItem item = Assert.Single(menu.Items.OfType<MenuItem>(), entry => Equals(entry.Header, label));
        Assert.False(item.IsEnabled);
        Assert.True(ToolTip.GetShowOnDisabled(item));
        Assert.Equal(explanation, ToolTip.GetTip(item));
    }

    [AvaloniaFact]
    public void OpenLinkKeepsTheAdapterExplanationVerbatim()
    {
        using var scene = new ConsoleInteractionScene();
        scene.Adapters.UnavailableReason = "Link opening is unavailable";
        scene.View.Resources["Nvt.Console.List.Menu.LinkOpeningUnavailable"] = "Cannot open links";

        scene.Key(Key.Apps);

        MenuItem item = scene.View.RowInteraction!.OpenMenu!.Items.OfType<MenuItem>().Last();
        Assert.False(item.IsEnabled);
        Assert.Equal("Link opening is unavailable", ToolTip.GetTip(item));
    }

    [AvaloniaFact]
    public void RowCopyMatchesTheExistingExportFormat()
    {
        using var scene = new ConsoleInteractionScene(count: 1);
        scene.Controller.RowCommands.Create(ConsoleRowAction.CopyRow, new(1)).Execute(null);
        Assert.Equal(ConsoleExportFormatter.FormatVisible(scene.Controller.Projection, scene.Controller.ExportOptions), Assert.Single(scene.Adapters.Copied));
    }

    [AvaloniaFact]
    public void CopyCommandEnablesItsConsumerAfterSelectionChanges()
    {
        using var scene = new ConsoleInteractionScene();
        var button = new Button { Command = scene.Controller.CopySelectionCommand };
        scene.Key(Key.A, RawInputModifiers.Control);
        Assert.True(button.IsEnabled);
    }

    [AvaloniaFact]
    public void CopyCommandObserversAreIsolated()
    {
        using var errors = new ConsoleDispatcherExceptionScope();
        using var scene = new ConsoleInteractionScene();
        var notified = 0;
        EventHandler failure = (_, _) => throw new InvalidOperationException("Injected observer failure");
        scene.Controller.CopySelectionCommand.CanExecuteChanged += failure;
        scene.Controller.CopySelectionCommand.CanExecuteChanged += (_, _) => notified++;
        scene.Key(Key.A, RawInputModifiers.Control);
        scene.Controller.CopySelectionCommand.CanExecuteChanged -= failure;
        Assert.True(notified > 0);
        Assert.NotEmpty(errors.Errors);
    }

    [AvaloniaFact]
    public void SourceCopyUsesTheStableSourceId()
    {
        using var scene = new ConsoleInteractionScene();
        scene.Controller.RowCommands.Create(ConsoleRowAction.CopySource, new(1)).Execute(null);
        Assert.Equal("app", Assert.Single(scene.Adapters.Copied));
    }

    [AvaloniaFact]
    public void DisposedControllerCannotCopyThroughRetainedCommands()
    {
        using var scene = new ConsoleInteractionScene();
        scene.Key(Key.A, RawInputModifiers.Control);
        var command = scene.Controller.CopySelectionCommand;
        scene.Controller.Dispose();
        command.Execute(null);
        Assert.Empty(scene.Adapters.Copied);
    }

    [AvaloniaFact]
    public void ControlEndResumesFollowing()
    {
        using var scene = new ConsoleInteractionScene();
        scene.Click(1);
        scene.Key(Key.End, RawInputModifiers.Control);
        Assert.IsType<ConsoleFollow.Following>(scene.Controller.ViewState.Follow);
    }

    [AvaloniaFact]
    public void RowMenuCopiesTheMessageThroughTheAdapter()
    {
        using var scene = new ConsoleInteractionScene();
        var menu = ConsoleMenuBuilder.Row(scene.View, scene.Controller.Projection.Rows[0], null);
        menu.Items.OfType<MenuItem>().First().Command!.Execute(null);
        Assert.Equal("https://example.test/1\nsecond line", Assert.Single(scene.Adapters.Copied));
    }

    [AvaloniaFact]
    public void RowMenuToggleExpandsItsRow()
    {
        using var scene = new ConsoleInteractionScene();
        var menu = ConsoleMenuBuilder.Row(scene.View, scene.Controller.Projection.Rows[0], null);
        menu.Items.OfType<MenuItem>().ElementAt(3).Command!.Execute(null);
        Assert.Contains(new ConsoleRowId(1), scene.Controller.ViewState.ExpandedIds);
    }

    [AvaloniaFact]
    public void RowMenuOpenUsesTheInjectedAdapter()
    {
        using var scene = new ConsoleInteractionScene();
        var menu = ConsoleMenuBuilder.Row(scene.View, scene.Controller.Projection.Rows[0], null);
        menu.Items.OfType<MenuItem>().Last().Command!.Execute(null);
        Assert.Equal(new LinkTarget(LinkKind.Url, "https://example.test/1"), Assert.Single(scene.Adapters.Opened));
    }

    [AvaloniaFact]
    public void RowMenuFiltersByItsSource()
    {
        using var scene = new ConsoleInteractionScene();
        scene.Controller.RowCommands.Create(ConsoleRowAction.FilterSource, new(1)).Execute(null);
        Assert.Equal("app", Assert.Single(scene.Controller.Filter.SelectedSources));
    }

    [AvaloniaFact]
    public void RowMenuFiltersByItsLevel()
    {
        using var scene = new ConsoleInteractionScene();
        scene.Controller.RowCommands.Create(ConsoleRowAction.FilterLevel, new(1)).Execute(null);
        Assert.Equal(LogLevel.Info, Assert.Single(scene.Controller.Filter.EnabledLevels));
    }

    [AvaloniaFact]
    public void ClickReplacesThePreviousRowSelection()
    {
        using var scene = new ConsoleInteractionScene();
        scene.Click(1);
        scene.Click(3);
        Assert.Equal([3L], scene.Controller.ViewState.Selection.ToArray());
    }

    [AvaloniaFact]
    public void ShiftClickSelectsTheInclusiveRange()
    {
        using var scene = new ConsoleInteractionScene();
        scene.Click(1);
        scene.Click(3, RawInputModifiers.Shift);
        Assert.Equal([1L, 2L, 3L], scene.Controller.ViewState.Selection.Order().ToArray());
    }

    [AvaloniaFact]
    public void ControlClickTogglesAnIndependentRowSelection()
    {
        using var scene = new ConsoleInteractionScene(message: "message");
        scene.Click(1);
        scene.Click(3, RawInputModifiers.Control);
        Assert.Equal([1L, 3L], scene.Controller.ViewState.Selection.Order().ToArray());
    }

    [AvaloniaFact]
    public void ControlASelectsAllProjectedRawIdentities()
    {
        using var scene = new ConsoleInteractionScene();
        scene.Key(Key.A, RawInputModifiers.Control);
        Assert.Equal([1L, 2L, 3L, 4L], scene.Controller.ViewState.Selection.Order().ToArray());
    }

    [AvaloniaFact]
    public void CopyExcludesFilteredHiddenSelections()
    {
        using var scene = new ConsoleInteractionScene();
        scene.Key(Key.A, RawInputModifiers.Control);
        scene.Controller.SetSelectedSources(["app"]);
        ConsoleInteractionWindow.Pump(scene.Window);
        scene.Key(Key.C, RawInputModifiers.Control);
        Assert.DoesNotContain("[dxf]", Assert.Single(scene.Adapters.Copied), StringComparison.Ordinal);
    }

    [AvaloniaFact]
    [Trait("Category", "Performance")]
    public void CopyAllReadsEachRowIdOnceForIndexingAndOnceForLookup()
    {
        long small = CopyAllIdReads(5_000);
        long large = CopyAllIdReads(10_000);

        Assert.Equal(10_000L, small);
        Assert.Equal(2 * small, large);
    }

    private static long CopyAllIdReads(int count)
    {
        using var store = new ConsoleTestStore(maxEntries: count);
        Assert.True(store.Store.AddBatch(store.Store.Generation, Enumerable.Range(1, count)
            .Select(index => new LogWrite(LogLevel.Info, "app", new InMemoryLogTextContent($"message {index}")))));
        using var scene = new ConsoleInteractionScene(count: 0, store: store);
        scene.Key(Key.A, RawInputModifiers.Control);
        Assert.Equal(count, scene.Controller.ViewState.Selection.Count);
        long before = scene.Controller.RowCommands.SelectionIdReads;

        scene.Key(Key.C, RawInputModifiers.Control);

        Assert.Equal(ConsoleCopyText.MaximumCharacters, Assert.Single(scene.Adapters.Copied).Length);
        return scene.Controller.RowCommands.SelectionIdReads - before;
    }

    [AvaloniaFact]
    public void CopyRejectsASelectionChangeBeyondTheClipboardLimit()
    {
        using var content = new ConsoleMeasureContent(new string('a', ConsoleCopyText.MaximumCharacters));
        using var scene = new ConsoleInteractionScene(count: 2, content: content);
        scene.Key(Key.A, RawInputModifiers.Control);
        content.OnRead = () => scene.Controller.RequestViewState(scene.Controller.ViewState with { Selection = [1] });
        long before = scene.Controller.RowCommands.SelectionIdReads;

        scene.Controller.CopySelectionCommand.Execute(null);

        Assert.Equal(4L, scene.Controller.RowCommands.SelectionIdReads - before);
        Assert.Equal([1L], scene.Controller.ViewState.Selection);
        Assert.Empty(scene.Adapters.Copied);
    }

    [AvaloniaFact]
    public void CopyIsBoundedForLargeMessages()
    {
        using var scene = new ConsoleInteractionScene(count: 1, message: new string('a', 200_000));
        scene.Key(Key.A, RawInputModifiers.Control);
        scene.Key(Key.C, RawInputModifiers.Control);
        Assert.Equal(ConsoleCopyText.MaximumCharacters, Assert.Single(scene.Adapters.Copied).Length);
    }

    [AvaloniaFact]
    public void EscapeClearsSelection()
    {
        using var scene = new ConsoleInteractionScene();
        scene.Key(Key.A, RawInputModifiers.Control);
        scene.Key(Key.Escape);
        Assert.Empty(scene.Controller.ViewState.Selection);
    }

    [AvaloniaFact]
    public void ShiftDownExtendsTheRange()
    {
        using var scene = new ConsoleInteractionScene();
        scene.Click(1);
        scene.Key(Key.Down, RawInputModifiers.Shift);
        Assert.Equal([1L, 2L], scene.Controller.ViewState.Selection.Order().ToArray());
    }

    [AvaloniaTheory]
    [InlineData(RawInputModifiers.None)]
    [InlineData(RawInputModifiers.Shift)]
    public void EndThenUpNavigatesFromTheLastVirtualizedRow(RawInputModifiers modifiers)
    {
        using var scene = new ConsoleInteractionScene(count: 500, message: "message");
        var host = ConsoleInteractionWindow.Host(scene.View);
        host.Offset = default;
        ConsoleInteractionWindow.Pump(scene.Window);
        scene.Click(1);
        Assert.DoesNotContain(host.Children.OfType<ConsoleRowPresenter>(), row => row.RowId == new ConsoleRowId(500));

        scene.SendKey(Key.End);
        scene.SendKey(Key.Up, modifiers);

        Assert.Equal(499, scene.View.RowInteraction!.FocusedEntry);
        Assert.True(scene.Row(499).IsFocused);
        Assert.Equal(Enumerable.Range(499, modifiers == RawInputModifiers.Shift ? 2 : 1).Select(value => (long)value),
            scene.Controller.ViewState.Selection.Order().ToArray());
    }

    // The view follows the newest row here, so revealing the target must survive the layout that follows.
    [AvaloniaFact]
    public void HomeWhileFollowingFocusesTheFirstRow()
    {
        using var scene = new ConsoleInteractionScene(count: 500, message: "message");
        var host = ConsoleInteractionWindow.Host(scene.View);
        scene.View.Focus(NavigationMethod.Tab);
        ConsoleInteractionWindow.Pump(scene.Window);
        Assert.IsType<ConsoleFollow.Following>(scene.Controller.ViewState.Follow);
        Assert.True(host.Offset.Y > 0);

        scene.SendKey(Key.Home);

        Assert.Equal(1, scene.View.RowInteraction!.FocusedEntry);
        Assert.True(scene.Row(1).IsFocused);
        Assert.Equal([1L], scene.Controller.ViewState.Selection.Order().ToArray());
        Assert.Equal(0, host.Offset.Y);
    }

    // Revealing the target pauses the view, which projects the newest events. The old row of the target is then stale.
    [AvaloniaFact]
    public void ShiftEndKeepsTheRangeWhenTheTargetGroupGrowsDuringTheMove()
    {
        using var scene = new ConsoleInteractionScene(count: 60);
        scene.Publish("tail");
        scene.Controller.ToggleDedupeCommand.Execute(null);
        ConsoleInteractionWindow.Pump(scene.Window);
        scene.Key(Key.Home);
        scene.SendKey(Key.Home);
        Assert.Equal(1, scene.View.RowInteraction!.FocusedEntry);
        Assert.Equal(61, scene.Controller.Projection.Rows.Length);
        scene.Controller.Resume();
        ConsoleInteractionWindow.Pump(scene.Window);

        // The newer event arrives inside the layout that the move itself asks for.
        var published = false;
        ConsoleInteractionWindow.Host(scene.View).LayoutUpdated += (_, _) =>
        {
            if (published) return;
            published = true;
            scene.Publish("tail");
            scene.Window.Dispatcher.RunJobs();
        };
        scene.SendKey(Key.End, RawInputModifiers.Shift);

        Assert.True(published);
        Assert.True(scene.Controller.ViewState.Selection.Count >= 61,
            "selected " + string.Join(",", scene.Controller.ViewState.Selection.Order()));
    }

    [AvaloniaTheory]
    [InlineData(Key.Down, 2)]
    [InlineData(Key.PageDown, 4)]
    [InlineData(Key.End, 4)]
    public void NavigationMovesTheFocusedRow(Key key, long expected)
    {
        using var scene = new ConsoleInteractionScene();
        scene.Click(1);
        scene.Key(key);
        Assert.Equal(expected, scene.View.RowInteraction!.FocusedEntry);
        Assert.True(scene.Row(expected).IsFocused);
    }

    [AvaloniaTheory]
    [InlineData(Key.Up, 3)]
    [InlineData(Key.PageUp, 1)]
    [InlineData(Key.Home, 1)]
    public void NavigationReturnsTowardTheFirstRow(Key key, long expected)
    {
        using var scene = new ConsoleInteractionScene();
        scene.Click(4);
        scene.Key(key);
        Assert.Equal(expected, scene.View.RowInteraction!.FocusedEntry);
    }

    [AvaloniaTheory]
    [InlineData(Key.PageDown, 1)]
    [InlineData(Key.PageUp, -1)]
    public void PagingOverExpandedRowsMovesOneViewport(Key key, int direction)
    {
        using var scene = new ConsoleInteractionScene(count: 80, message: "first\nsecond\nthird");
        scene.Controller.RequestViewState(scene.Controller.ViewState with
        { ExpandedIds = scene.Controller.Projection.Rows.Select(row => row.Id).ToImmutableHashSet() });
        var host = ConsoleInteractionWindow.Host(scene.View);
        ConsoleInteractionWindow.Pump(scene.Window);
        host.Offset = default;
        ConsoleInteractionWindow.Pump(scene.Window);
        scene.View.Focus(NavigationMethod.Tab);
        // Home and End focus a row without the click that would collapse it.
        scene.SendKey(direction > 0 ? Key.Home : Key.End);
        var start = scene.View.RowInteraction!.FocusedEntry!.Value;
        var whole = (long)(host.Viewport.Height / scene.Row(start).Bounds.Height);
        Assert.InRange(whole, 2, 8);

        // Continue past the rows measured at either end into the virtualized middle of the list.
        for (var page = 1; page <= 5; page++)
        {
            scene.SendKey(key);
            var expected = start + (direction * whole * page);
            Assert.Equal(expected, scene.View.RowInteraction!.FocusedEntry);
            Assert.True(scene.Row(expected).IsFocused);
        }
    }

    [AvaloniaFact]
    public void PagingWithinOneTallRowStopsAtBothEnds()
    {
        using var scene = new ConsoleInteractionScene(count: 1, message: string.Join('\n', Enumerable.Repeat("line", 30)));
        scene.Key(Key.Enter);
        var host = ConsoleInteractionWindow.Host(scene.View);
        var page = host.Viewport.Height;
        var bottom = host.Extent.Height - page;
        Assert.InRange(bottom, page + 1, 2 * page - 1);
        Assert.Equal(0, host.Offset.Y);

        scene.SendKey(Key.PageDown);
        Assert.Equal(page, host.Offset.Y);
        scene.SendKey(Key.PageDown);
        Assert.Equal(bottom, host.Offset.Y);
        scene.SendKey(Key.PageDown);
        Assert.Equal(bottom, host.Offset.Y);
        scene.SendKey(Key.PageUp);
        Assert.Equal(bottom - page, host.Offset.Y);
        scene.SendKey(Key.PageUp);
        Assert.Equal(0, host.Offset.Y);
        scene.SendKey(Key.PageUp);
        Assert.Equal(0, host.Offset.Y);
        Assert.True(scene.Row(1).IsFocused);
    }

    [AvaloniaFact]
    public void PageDownToATallerRowDoesNotScrollPastUnreadRows()
    {
        using var scene = new ConsoleInteractionScene(count: 32, message: "first\nsecond\nthird");
        var host = ConsoleInteractionWindow.Host(scene.View);
        var rows = (int)(host.Viewport.Height / host.ScrollSize.Height);
        var next = 1 + (2 * rows);
        // Measure the destination while following the tail, before navigating from the top.
        scene.Controller.RequestViewState(scene.Controller.ViewState with { ExpandedIds = [new(next)] });
        ConsoleInteractionWindow.Pump(scene.Window);
        Assert.True(scene.Row(next).Bounds.Height > host.ScrollSize.Height);
        scene.Key(Key.Home);
        scene.SendKey(Key.PageDown);
        var bottom = host.Offset.Y + host.Viewport.Height;

        scene.SendKey(Key.PageDown, RawInputModifiers.Shift);

        Assert.Equal(next, scene.View.RowInteraction!.FocusedEntry);
        Assert.Equal(Enumerable.Range(rows + 1, rows + 1).Select(value => (long)value), scene.Controller.ViewState.Selection.Order());
        Assert.Equal(bottom, host.Offset.Y);
    }

    [AvaloniaTheory]
    [InlineData(Key.Enter)]
    [InlineData(Key.Space)]
    public void ActivationTogglesExpansion(Key key)
    {
        using var scene = new ConsoleInteractionScene();
        scene.Key(key);
        Assert.Contains(new ConsoleRowId(1), scene.Controller.ViewState.ExpandedIds);
    }

    [AvaloniaFact]
    public void HeaderUsesAnExistingCatalogGlyph()
    {
        using var scene = new ConsoleInteractionScene();
        Assert.Equal(NvtIcons.DataObject, new ConsoleHeader().GetLogicalDescendants().OfType<TextBlock>()
            .First(label => label.Classes.Contains("nvtIcon")).Text);
    }

    [AvaloniaFact]
    public void ConflictingSourceRegistriesAreRejected()
    {
        using var store = new ConsoleTestStore();
        Assert.Throws<ArgumentException>(() => { using var rejected = store.Controller(new() { SourceRegistry = [new("other", "Other")] }); });
    }

    [AvaloniaFact]
    public void MatchingSourceRegistriesAreAccepted()
    {
        using var store = new ConsoleTestStore();
        using var controller = store.Controller(new() { SourceRegistry = [new("app", "Application"), new("dxf", "Drawing"), new("idle", "Idle")] });
        Assert.Equal(3, controller.Options.SourceRegistry.Length);
    }
    [AvaloniaFact]
    public void EscapeClearsRetainedSelectionWithNoVisibleRows()
    {
        using var scene = new ConsoleInteractionScene();
        scene.Key(Key.A, RawInputModifiers.Control);
        scene.Controller.SetSearchText("missing");
        ConsoleInteractionWindow.Pump(scene.Window);
        Assert.Empty(scene.Controller.Projection.Rows);
        Assert.NotEmpty(scene.Controller.ViewState.Selection);
        scene.Key(Key.Escape);
        Assert.Empty(scene.Controller.ViewState.Selection);
    }

    [AvaloniaFact]
    public void ControlEndResumesFollowingWithNoVisibleRows()
    {
        using var scene = new ConsoleInteractionScene();
        scene.Click(1);
        scene.Controller.SetSearchText("missing");
        ConsoleInteractionWindow.Pump(scene.Window);
        Assert.Empty(scene.Controller.Projection.Rows);
        Assert.IsType<ConsoleFollow.Paused>(scene.Controller.ViewState.Follow);
        scene.Key(Key.End, RawInputModifiers.Control);
        Assert.IsType<ConsoleFollow.Following>(scene.Controller.ViewState.Follow);
    }

    [AvaloniaTheory]
    [InlineData(Key.Up)]
    [InlineData(Key.Down)]
    [InlineData(Key.Left)]
    [InlineData(Key.Right)]
    public void ArrowKeysLeaveEmptyResultsUnchanged(Key key)
    {
        using var scene = new ConsoleInteractionScene();
        scene.Click(1);
        scene.Controller.SetSearchText("missing");
        ConsoleInteractionWindow.Pump(scene.Window);
        Assert.Empty(scene.Controller.Projection.Rows);
        var state = scene.Controller.ViewState;
        var focused = scene.View.RowInteraction!.FocusedEntry;
        scene.Key(key);
        Assert.Same(state, scene.Controller.ViewState);
        Assert.Equal(focused, scene.View.RowInteraction.FocusedEntry);
    }

}
