// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Nvt.Core.Avalonia.LogConsole;
using Nvt.Core.LogConsole;
using Nvt.Core.Time;
using Xunit;

namespace Nvt.Core.Avalonia.Tests.LogConsole;

public sealed class ConsoleCommandReentrancyTests
{
    [AvaloniaFact]
    public void SelectionCopyRejectsSourceFilterDuringFormatting()
    {
        using var content = new ConsoleMeasureContent("message");
        using var scene = new ConsoleInteractionScene(content: content);
        scene.Controller.RequestViewState(scene.Controller.ViewState with { Selection = [1] });
        content.OnRead = () => scene.Controller.SetSelectedSources(["dxf"]);
        scene.Controller.CopySelectionCommand.Execute(null);
        Assert.Empty(scene.Adapters.Copied);
    }

    [AvaloniaFact]
    public void SelectionCopyRejectsSelectionClearDuringFormatting()
    {
        using var content = new ConsoleMeasureContent("message");
        using var scene = new ConsoleInteractionScene(content: content);
        scene.Controller.RequestViewState(scene.Controller.ViewState with { Selection = [1] });
        content.OnRead = () => scene.Controller.RequestViewState(scene.Controller.ViewState with { Selection = [] });
        scene.Controller.CopySelectionCommand.Execute(null);
        Assert.Empty(scene.Adapters.Copied);
    }

    [AvaloniaFact]
    public void RowCopyRejectsFilterChangeDuringValidation()
    {
        using var content = new ConsoleMeasureContent("message");
        using var scene = new ConsoleInteractionScene(content: content);
        scene.Controller.SetSearchText("message");
        // Availability reads no content: execution capture, formatting, then the final validation capture.
        content.OnRead = () => content.OnRead = () => content.OnRead = () =>
            scene.Controller.SetSelectedSources(["dxf"]);
        scene.Controller.RowCommands.Create(ConsoleRowAction.CopyRow, new(1)).Execute(null);
        Assert.Empty(scene.Adapters.Copied);
        Assert.Equal(["dxf"], scene.Controller.Filter.SelectedSources);
    }

    [AvaloniaFact]
    public void MessageCopyRejectsSelectionChangeDuringFormatting()
    {
        using var content = new ConsoleMeasureContent("message");
        using var scene = new ConsoleInteractionScene(content: content);
        content.OnRead = () => scene.Controller.RequestViewState(scene.Controller.ViewState with { Selection = [1] });
        scene.Controller.RowCommands.Create(ConsoleRowAction.CopyMessage, new(1)).Execute(null);
        Assert.Empty(scene.Adapters.Copied);
    }

    [AvaloniaFact]
    public void SourceCopyRejectsFilterChangeDuringValidation()
    {
        using var content = new ConsoleMeasureContent("message");
        using var scene = new ConsoleInteractionScene(content: content);
        scene.Controller.SetSearchText("message");
        // Availability and source formatting read no content: the second search read is final validation.
        content.OnRead = () => content.OnRead = () =>
            scene.Controller.SetSelectedSources(["dxf"]);
        scene.Controller.RowCommands.Create(ConsoleRowAction.CopySource, new(1)).Execute(null);
        Assert.Empty(scene.Adapters.Copied);
        Assert.Equal(["dxf"], scene.Controller.Filter.SelectedSources);
    }

    [AvaloniaFact]
    public void RowCopyRejectsRestoredFilterDuringFormatting()
    {
        using var content = new ConsoleMeasureContent("message");
        using var scene = new ConsoleInteractionScene(content: content);
        content.OnRead = () =>
        {
            scene.Controller.SetSelectedSources(["dxf"]);
            scene.Controller.SetSelectedSources([]);
        };
        scene.Controller.RowCommands.Create(ConsoleRowAction.CopyRow, new(1)).Execute(null);
        Assert.Empty(scene.Adapters.Copied);
    }

    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void CopyDeliversWhenEntriesArriveDuringFormatting(bool selection, bool refresh)
    {
        using var content = new ConsoleMeasureContent("message");
        using var scene = new ConsoleInteractionScene(count: 1, content: content);
        var command = CopyCommand(scene.Controller, selection);
        content.OnRead = () =>
        {
            scene.Publish("later");
            if (refresh) ConsoleTestView.Pump(scene.Window);
        };

        command.Execute(null);

        if (!refresh) ConsoleTestView.Pump(scene.Window);
        Assert.Equal(2, scene.Controller.Projection.EventCount);
        Assert.Equal(ConsoleInteractionScene.WithLocalTime("{time} [Info] [app] message"), Assert.Single(scene.Adapters.Copied));
    }

    [AvaloniaFact]
    public void DeliveryChecksRejectUnannouncedEvictionWithoutCapturingAnotherSnapshot()
    {
        var reads = 0;
        var clock = new DelegateTimeProvider(() =>
        {
            Interlocked.Increment(ref reads);
            return DateTimeOffset.UnixEpoch;
        });
        using var store = new ConsoleTestStore(maxEntries: 2, clock: clock);
        using var scene = new ConsoleInteractionScene(count: 2, store: store);
        store.Store.SetReady(false);
        var controller = scene.Controller;
        var projection = controller.Projection;
        var version = controller.CommandStateVersion;
        var inputs = controller.InputVersion;
        scene.Publish("later");

        // Every snapshot reads the clock before pinning a publication and leasing its entries.
        var before = reads;
        Assert.False(controller.IsCopyCurrent(inputs, projection, [projection.Rows[0]]));
        Assert.True(controller.IsCopyCurrent(inputs, projection, [projection.Rows[1]]));
        Assert.False(controller.IsCommandStateCurrent(version, projection));
        Assert.Equal(before, reads);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void CopyRejectsEvictionDuringFinalSearch(bool selection)
    {
        using var store = new ConsoleTestStore(maxEntries: 1);
        using var content = new ConsoleMeasureContent("message");
        using var scene = new ConsoleInteractionScene(count: 1, content: content, store: store);
        scene.Controller.SetSearchText("message");
        var command = CopyCommand(scene.Controller, selection);
        // The third read searches the validation snapshot after the initial search and formatting.
        content.OnRead = () => content.OnRead = () => content.OnRead = () => scene.Publish("later");

        command.Execute(null);

        using var latest = store.Store.CaptureSnapshot();
        Assert.Equal(2, Assert.Single(latest.Entries).EntryId);
        Assert.Empty(scene.Adapters.Copied);
    }

    private static System.Windows.Input.ICommand CopyCommand(ConsoleController controller, bool selection)
    {
        if (!selection) return controller.RowCommands.Create(ConsoleRowAction.CopyRow, Assert.Single(controller.Projection.Rows).Id);
        controller.RequestViewState(controller.ViewState with { Selection = [1] });
        return controller.CopySelectionCommand;
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void CopyRejectsGroupGrowthDuringFormatting(bool selection)
    {
        using var content = new ConsoleMeasureContent("message");
        using var scene = new ConsoleInteractionScene(count: 1, content: content);
        scene.Controller.ToggleDedupeCommand.Execute(null);
        ConsoleTestView.Pump(scene.Window);
        var command = CopyCommand(scene.Controller, selection);
        content.OnRead = () => scene.Publish("message");

        command.Execute(null);

        ConsoleTestView.Pump(scene.Window);
        Assert.Equal(2, Assert.Single(scene.Controller.Projection.Rows).Count);
        Assert.Empty(scene.Adapters.Copied);
    }

    [AvaloniaFact]
    public void OpenLinkRejectsEvictionDuringAvailabilityBeforeNotification()
    {
        using var store = new ConsoleTestStore(maxEntries: 1);
        using var scene = new ConsoleInteractionScene(count: 1, store: store);
        store.Store.SetReady(false);
        var command = scene.Controller.RowCommands.Create(ConsoleRowAction.OpenLink, new(1),
            new(LinkKind.Url, "https://example.test/1"));
        // CanExecute queries first, then Execute checks the adapter against its fresh projection.
        scene.Adapters.OnAvailability = () => scene.Adapters.OnAvailability = () => scene.Publish("later");

        command.Execute(null);

        using var latest = store.Store.CaptureSnapshot();
        Assert.Equal(2, Assert.Single(latest.Entries).EntryId);
        Assert.Empty(scene.Adapters.Opened);
    }

    [AvaloniaTheory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void RowMenuCopyRejectsViewStateChangeDuringValidation(int item)
    {
        using var content = new ConsoleMeasureContent("message");
        using var scene = new ConsoleInteractionScene(content: content);
        scene.Controller.SetSearchText("message");
        ConsoleInteractionWindow.Pump(scene.Window);
        var menu = ConsoleMenuBuilder.Row(scene.View, scene.Controller.Projection.Rows[0], null);
        content.OnRead = () => content.OnRead = () =>
            scene.Controller.RequestViewState(scene.Controller.ViewState with { ExpandedIds = [new(1)] });
        menu.Items.OfType<MenuItem>().ElementAt(item).Command!.Execute(null);
        Assert.Empty(scene.Adapters.Copied);
    }

    [AvaloniaFact]
    public void SingleLinkRejectsViewStateChangeDuringAvailability()
    {
        using var scene = new ConsoleInteractionScene(count: 1);
        scene.Adapters.OnAvailability = () => scene.Adapters.OnAvailability = () =>
            scene.Controller.RequestViewState(scene.Controller.ViewState with { ExpandedIds = [new(1)] });
        scene.Key(Key.Enter, RawInputModifiers.Control);
        Assert.Empty(scene.Adapters.Opened);
    }

    [AvaloniaFact]
    public void RowMenuOpenRejectsSourceFilterDuringAvailability()
    {
        using var scene = new ConsoleInteractionScene(count: 1);
        var menu = ConsoleMenuBuilder.Row(scene.View, scene.Controller.Projection.Rows[0], null);
        scene.Adapters.OnAvailability = () => scene.Adapters.OnAvailability = () => scene.Controller.SetSelectedSources(["dxf"]);
        menu.Items.OfType<MenuItem>().Last().Command!.Execute(null);
        Assert.Empty(scene.Adapters.Opened);
    }

    [AvaloniaFact]
    public void LinkChoiceRejectsSearchChangeDuringAvailability()
    {
        using var scene = new ConsoleInteractionScene(count: 1, message: "https://example.test/first https://example.test/second");
        scene.Key(Key.Enter, RawInputModifiers.Control);
        var menu = Assert.IsType<MenuFlyout>(scene.View.RowInteraction!.OpenMenu);
        scene.Adapters.OnAvailability = () => scene.Adapters.OnAvailability = () => scene.Controller.SetSearchText("missing");
        menu.Items.OfType<MenuItem>().First().Command!.Execute(null);
        Assert.Empty(scene.Adapters.Opened);
    }

    [AvaloniaFact]
    public void PointerLinkRejectsViewStateChangeDuringAvailability()
    {
        using var scene = new ConsoleInteractionScene(count: 1);
        scene.Adapters.OnAvailability = () => scene.Adapters.OnAvailability = () =>
            scene.Controller.RequestViewState(scene.Controller.ViewState with { ExpandedIds = [new(1)] });
        scene.Click(1, RawInputModifiers.Control);
        Assert.Empty(scene.Adapters.Opened);
    }

    [AvaloniaFact]
    public void RowMenuLinkChoiceRejectsSearchChangeDuringAvailability()
    {
        using var scene = new ConsoleInteractionScene(count: 1, message: "https://example.test/first https://example.test/second");
        var menu = ConsoleMenuBuilder.Row(scene.View, scene.Controller.Projection.Rows[0], null);
        var choices = menu.Items.OfType<MenuItem>().Last();
        scene.Adapters.OnAvailability = () => scene.Adapters.OnAvailability = () => scene.Controller.SetSearchText("missing");
        choices.Items.OfType<MenuItem>().First().Command!.Execute(null);
        Assert.Empty(scene.Adapters.Opened);
    }

    [AvaloniaFact]
    public void OpenLinkRejectsSelectionChangeDuringContentRead()
    {
        using var fixture = new ConsoleTestStore();
        using var content = new ConsoleMeasureContent("https://example.test/1");
        fixture.Store.Add(new LogWrite(LogLevel.Info, "app", content));
        fixture.Fence();
        var adapters = new ConsoleInteractionAdapters();
        using var controller = fixture.Controller(opener: adapters);
        content.OnRead = () => controller.RequestViewState(controller.ViewState with { Selection = [1] });
        controller.RowCommands.Create(ConsoleRowAction.OpenLink, new(1), new(LinkKind.Url, "https://example.test/1")).Execute(null);
        Assert.Empty(adapters.Opened);
    }

    [AvaloniaTheory]
    [InlineData(0, "message")]
    [InlineData(1, "{time} [Info] [app] message")]
    [InlineData(2, "app")]
    public void CopyWithSearchDeliversExactlyOnceWithoutStateChange(int action, string expected)
    {
        using var content = new ConsoleMeasureContent("message");
        using var scene = new ConsoleInteractionScene(content: content);
        scene.Controller.SetSearchText("message");
        scene.Controller.RowCommands.Create((ConsoleRowAction)action, new(1)).Execute(null);
        Assert.Equal(ConsoleInteractionScene.WithLocalTime(expected), Assert.Single(scene.Adapters.Copied));
    }

    [AvaloniaFact]
    public void SelectionCopyDeliversExactlyOnceWithoutStateChange()
    {
        using var content = new ConsoleMeasureContent("message");
        using var scene = new ConsoleInteractionScene(content: content);
        scene.Controller.RequestViewState(scene.Controller.ViewState with { Selection = [1] });
        scene.Controller.CopySelectionCommand.Execute(null);
        Assert.Equal(ConsoleInteractionScene.WithLocalTime("{time} [Info] [app] message"), Assert.Single(scene.Adapters.Copied));
    }

    [AvaloniaFact]
    public void LinkChoiceOpensExactlyOnceWithoutStateChange()
    {
        using var scene = new ConsoleInteractionScene(count: 1, message: "https://example.test/first https://example.test/second");
        scene.Key(Key.Enter, RawInputModifiers.Control);
        var menu = Assert.IsType<MenuFlyout>(scene.View.RowInteraction!.OpenMenu);
        menu.Items.OfType<MenuItem>().Last().Command!.Execute(null);
        Assert.Equal(new(LinkKind.Url, "https://example.test/second"), Assert.Single(scene.Adapters.Opened));
    }
}
