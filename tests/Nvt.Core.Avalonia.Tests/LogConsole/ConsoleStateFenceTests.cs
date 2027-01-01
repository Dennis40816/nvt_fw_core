// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Headless.XUnit;
using Nvt.Core.Avalonia.LogConsole;
using Nvt.Core.LogConsole;
using Xunit;

namespace Nvt.Core.Avalonia.Tests.LogConsole;

public sealed class ConsoleStateFenceTests
{
    [AvaloniaTheory]
    [InlineData(0)]
    [InlineData(1)]
    public void SearchRefreshPublishesAfterExportChange(int option)
    {
        using var fixture = new ConsoleTestStore();
        using var content = new ConsoleMeasureContent("message");
        fixture.Store.Add(new LogWrite(LogLevel.Info, "app", content));
        fixture.Fence();
        using var controller = fixture.Controller();
        var reads = content.ReadCount;
        controller.SetSearchText("missing");
        var command = new[] { controller.ToggleExportTimeCommand, controller.ToggleExportLevelCommand }[option];
        content.OnRead = () => command.Execute(null);
        ConsoleTestView.Pump();
        Assert.Empty(controller.Projection.Rows);
        Assert.Equal(2, content.ReadCount - reads);
    }

    [AvaloniaTheory]
    [InlineData(0)]
    [InlineData(1)]
    public void SearchRefreshBoundsRepeatedExportChanges(int option)
    {
        using var fixture = new ConsoleTestStore();
        using var content = new ConsoleMeasureContent("message");
        fixture.Store.Add(new LogWrite(LogLevel.Info, "app", content));
        fixture.Fence();
        using var controller = fixture.Controller();
        var previous = controller.Projection;
        var command = new[] { controller.ToggleExportTimeCommand, controller.ToggleExportLevelCommand }[option];
        Action? onRead = null;
        onRead = () => { command.Execute(null); content.OnRead = onRead; };
        var reads = content.ReadCount;
        content.OnRead = onRead;
        controller.SetSearchText("missing");
        ConsoleTestView.Pump();
        ConsoleTestView.Pump();
        Assert.Equal(2, content.ReadCount - reads);
        Assert.Same(previous, controller.Projection);
        Assert.Null(controller.RefreshError);
    }

    [AvaloniaFact]
    public void LiveSearchReadsOnlyNewMessagesAndReusesHiddenMisses()
    {
        using var fixture = new ConsoleTestStore();
        using var hit = new ConsoleMeasureContent("first MATCH");
        using var miss = new ConsoleMeasureContent("second");
        using var added = new ConsoleMeasureContent("third");
        fixture.Store.Add(new LogWrite(LogLevel.Info, "app", hit));
        fixture.Store.Add(new LogWrite(LogLevel.Info, "app", miss));
        fixture.Fence();
        using var controller = fixture.Controller();
        controller.SetSearchText("match");
        ConsoleTestView.Pump();
        Assert.Single(controller.Projection.Rows);
        fixture.Store.Add(new LogWrite(LogLevel.Info, "match", added));
        fixture.Fence();
        var before = (Hit: hit.ReadCount, Miss: miss.ReadCount, Added: added.ReadCount);

        ConsoleTestView.Pump();

        Assert.Equal((0, 0, 1), (hit.ReadCount - before.Hit, miss.ReadCount - before.Miss, added.ReadCount - before.Added));
        Assert.Collection(controller.Projection.Rows,
            row => Assert.Equal(new ConsoleSearchHit(ConsoleSearchArea.Message, 6, 5), Assert.Single(row.SearchHits)),
            row => Assert.Equal(new ConsoleSearchHit(ConsoleSearchArea.Source, 0, 5), Assert.Single(row.SearchHits)));
        controller.ToggleOnlyMatchesCommand.Execute(null);
        ConsoleTestView.Pump();
        Assert.Empty(controller.Projection.Rows[1].SearchHits);
        Assert.Equal(before.Miss, miss.ReadCount);
        controller.SetSearchText("second");
        ConsoleTestView.Pump();
        Assert.Equal(new ConsoleSearchHit(ConsoleSearchArea.Message, 0, 6), Assert.Single(controller.Projection.Rows[1].SearchHits));
    }

    [AvaloniaFact]
    public void LiveSearchReadsTheNewGroupRepresentativeEvenWithTheSameTextVersion()
    {
        using var fixture = new ConsoleTestStore(maxEntries: 2);
        using var first = new ConsoleMeasureContent("match");
        using var latest = new ConsoleMeasureContent("match");
        fixture.Store.Add(new LogWrite(LogLevel.Info, "app", first));
        fixture.Fence();
        using var controller = fixture.Controller();
        controller.ToggleDedupeCommand.Execute(null);
        controller.SetSearchText("match");
        ConsoleTestView.Pump();
        var latestId = fixture.Store.Add(new LogWrite(LogLevel.Info, "app", latest));
        fixture.Fence();
        var before = latest.ReadCount;

        ConsoleTestView.Pump();

        Assert.Equal(1, latest.ReadCount - before);
        var row = Assert.Single(controller.Projection.Rows);
        Assert.Equal(2, row.Count);
        Assert.Single(row.SearchHits);

        var reads = latest.ReadCount;
        fixture.Store.Add(LogLevel.Info, "app", "other");
        fixture.Fence();
        ConsoleTestView.Pump();

        var survivor = Assert.Single(controller.Projection.Rows);
        Assert.Equal(latestId, Assert.Single(survivor.MemberSequences));
        Assert.Equal(new ConsoleSearchHit(ConsoleSearchArea.Message, 0, 5), Assert.Single(survivor.SearchHits));
        Assert.Equal(reads, latest.ReadCount);
    }

    [AvaloniaFact]
    public void SearchRefreshPublishesWhileEntriesKeepArriving()
    {
        using var fixture = new ConsoleTestStore();
        using var content = new ConsoleMeasureContent("message");
        fixture.Store.Add(new LogWrite(LogLevel.Info, "app", content));
        fixture.Fence();
        using var controller = fixture.Controller();
        var publications = new List<int>();
        controller.PropertyChanged += ConsoleTestView.OnProperty(nameof(controller.Projection),
            () => publications.Add(controller.Projection.EventCount));
        var arrivals = 0;
        void PublishNext()
        {
            // Only a new message needs a search read. Arm it after store admission has read it.
            if (++arrivals > 5) return;
            var next = new ConsoleMeasureContent($"arrival {arrivals}");
            fixture.Store.Add(new LogWrite(LogLevel.Info, "app", next));
            fixture.Fence();
            next.OnRead = PublishNext;
        }
        content.OnRead = PublishNext;
        controller.SetSearchText("missing");
        ConsoleTestView.Pump();
        Assert.Equal([1, 2, 3, 4, 5, 6], publications);
        Assert.Empty(controller.Projection.Rows);
    }

    [AvaloniaFact]
    public void LinkCanExecuteCancelsShutdownDuringAvailability()
    {
        using var fixture = new ConsoleTestStore();
        fixture.Store.Add(LogLevel.Info, "app", "https://example.test/1");
        fixture.Fence();
        var adapters = new ConsoleInteractionAdapters();
        using var controller = fixture.Controller(opener: adapters);
        var command = controller.RowCommands.Create(ConsoleRowAction.OpenLink, new(1),
            new(LinkKind.Url, "https://example.test/1"));
        adapters.OnAvailability = () => { controller.Dispose(); fixture.Store.Dispose(); };
        Assert.False(command.CanExecute(null));
        Assert.Empty(adapters.Opened);
    }

    [AvaloniaFact]
    public void LinkExecutionCancelsShutdownDuringAvailability()
    {
        using var fixture = new ConsoleTestStore();
        fixture.Store.Add(LogLevel.Info, "app", "https://example.test/1");
        fixture.Fence();
        var adapters = new ConsoleInteractionAdapters();
        using var controller = fixture.Controller(opener: adapters);
        var command = controller.RowCommands.Create(ConsoleRowAction.OpenLink, new(1),
            new(LinkKind.Url, "https://example.test/1"));
        adapters.OnAvailability = () => adapters.OnAvailability =
            () => { controller.Dispose(); fixture.Store.Dispose(); };
        Assert.Null(Record.Exception(() => command.Execute(null)));
        Assert.Empty(adapters.Opened);
    }

    [AvaloniaFact]
    public void CopyExecuteCancelsShutdownDuringSearchRead()
    {
        using var fixture = new ConsoleTestStore();
        using var content = new ConsoleMeasureContent("message");
        fixture.Store.Add(new LogWrite(LogLevel.Info, "app", content));
        fixture.Fence();
        var adapters = new ConsoleInteractionAdapters();
        using var controller = fixture.Controller(clipboard: adapters);
        var command = controller.RowCommands.Create(ConsoleRowAction.CopyMessage, new(1));
        controller.SetSearchText("message");
        content.OnRead = () => { controller.Dispose(); fixture.Store.Dispose(); };
        command.Execute(null);
        Assert.Empty(adapters.Copied);
    }

    [AvaloniaFact]
    public void SearchRefreshCancelsShutdownDuringContentRead()
    {
        using var fixture = new ConsoleTestStore();
        using var content = new ConsoleMeasureContent("message");
        fixture.Store.Add(new LogWrite(LogLevel.Info, "app", content));
        fixture.Fence();
        var adapters = new ConsoleInteractionAdapters();
        using var controller = fixture.Controller(clipboard: adapters, opener: adapters);
        controller.SetSearchText("message");
        content.OnRead = () => { controller.Dispose(); fixture.Store.Dispose(); };
        Assert.Null(Record.Exception(() => ConsoleTestView.Pump()));
        Assert.Null(controller.RefreshError);
        Assert.Empty(adapters.Copied);
        Assert.Empty(adapters.Opened);
    }

    [AvaloniaFact]
    public void LinkCanExecuteCancelsStoreDisposalDuringAvailability()
    {
        using var fixture = new ConsoleTestStore();
        fixture.Store.Add(LogLevel.Info, "app", "https://example.test/1");
        fixture.Fence();
        var adapters = new ConsoleInteractionAdapters();
        using var controller = fixture.Controller(opener: adapters);
        var command = controller.RowCommands.Create(ConsoleRowAction.OpenLink, new(1),
            new(LinkKind.Url, "https://example.test/1"));
        adapters.OnAvailability = fixture.Store.Dispose;
        Assert.False(command.CanExecute(null));
        Assert.Empty(adapters.Opened);
    }
}
