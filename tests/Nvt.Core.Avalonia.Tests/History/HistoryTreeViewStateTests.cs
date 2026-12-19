// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using Nvt.Core.Avalonia.History;
using Nvt.Core.History;
using Xunit;

namespace Nvt.Core.Avalonia.Tests.History;

public sealed class HistoryTreeViewStateTests
{
    [AvaloniaFact]
    public void ClearingEntriesRemovesPublishedRows()
    {
        var tree = new HistoryTreeView { Entries = [new("a", null, "Revision", "", null)] };

        tree.Entries = [];

        Assert.Empty(tree.Entries);
        Assert.Empty(tree.GetLogicalDescendants().OfType<Expander>());
    }

    [AvaloniaFact]
    public void EmptyHistoryCanReceiveItsFirstEntry()
    {
        var tree = new HistoryTreeView { Entries = [], CurrentId = "a", CurrentLabel = "Current" };
        var details = new object();

        tree.Entries = [new("a", null, "First", "", details)];

        Expander row = Assert.Single(tree.GetLogicalDescendants().OfType<Expander>());
        Assert.Equal("First Current", AutomationProperties.GetName(row));
        Assert.Same(details, row.Content);
    }

    [AvaloniaTheory]
    [InlineData(null)]
    [InlineData("missing")]
    [InlineData("A")]
    public void ClearingOrMissingCurrentIdRemovesTheAccessibleMarker(string? currentId)
    {
        var tree = new HistoryTreeView
        {
            Entries = [new("a", null, "Revision", "", null)],
            CurrentId = "a",
            CurrentLabel = "Current",
        };

        tree.CurrentId = currentId;

        Assert.Equal("Revision", AutomationProperties.GetName(
            Assert.Single(tree.GetLogicalDescendants().OfType<Expander>())));
    }

    [AvaloniaFact]
    public void ChangingCurrentLabelUpdatesTheExistingAccessibleRow()
    {
        var tree = new HistoryTreeView
        {
            Entries = [new("a", null, "Revision", "", null)],
            CurrentId = "a",
            CurrentLabel = "Current",
        };
        Expander row = Assert.Single(tree.GetLogicalDescendants().OfType<Expander>());

        tree.CurrentLabel = "Active";

        Assert.Equal("Revision Active", AutomationProperties.GetName(row));
    }

    [AvaloniaFact]
    public void ReplacingEntriesNotifiesObserversWithThePublishedSnapshot()
    {
        var tree = new HistoryTreeView { Entries = [new("a", null, "Old", "", null)] };
        IReadOnlyList<HistoryEntry> previous = tree.Entries;
        var changes = new List<AvaloniaPropertyChangedEventArgs>();
        tree.PropertyChanged += (_, change) => changes.Add(change);

        tree.Entries = [new("b", null, "New", "", null)];

        AvaloniaPropertyChangedEventArgs notification = Assert.Single(changes,
            change => change.Property == HistoryTreeView.EntriesProperty);
        Assert.Same(previous, notification.OldValue);
        Assert.Same(tree.Entries, notification.NewValue);
        Assert.Equal("b", Assert.Single(tree.Entries).Id);
    }

    [AvaloniaFact]
    public void RemovingDetailsTemplateRestoresUntemplatedContent()
    {
        var details = new object();
        var tree = new HistoryTreeView
        {
            Entries = [new("a", null, "Revision", "", details)],
            DetailsTemplate = new FuncDataTemplate<object>((_, _) => new TextBlock { Text = "Custom" }),
        };
        Expander row = Assert.Single(tree.GetLogicalDescendants().OfType<Expander>());

        tree.DetailsTemplate = null;

        Assert.Null(row.ContentTemplate);
        Assert.Same(details, row.Content);
    }
}
