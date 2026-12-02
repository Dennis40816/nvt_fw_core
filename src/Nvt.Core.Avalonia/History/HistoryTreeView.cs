// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.ObjectModel;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Nvt.Core.History;

namespace Nvt.Core.Avalonia.History;

/// <summary>Displays independent flat disclosure rows with history connections. Does not scroll.</summary>
/// <remarks>Properties and expansion are owned by the UI thread. Replace Entries to update the history.</remarks>
public sealed class HistoryTreeView : UserControl
{
    /// <summary>Defines the immutable entries snapshot.</summary>
    public static readonly DirectProperty<HistoryTreeView, IReadOnlyList<HistoryEntry>> EntriesProperty =
        AvaloniaProperty.RegisterDirect<HistoryTreeView, IReadOnlyList<HistoryEntry>>(nameof(Entries),
            control => control.Entries, (control, value) => control.Entries = value);
    /// <summary>Defines the current entry identifier.</summary>
    public static readonly StyledProperty<string?> CurrentIdProperty =
        AvaloniaProperty.Register<HistoryTreeView, string?>(nameof(CurrentId));
    /// <summary>Defines the host's accessible word for the current entry.</summary>
    public static readonly StyledProperty<string> CurrentLabelProperty =
        AvaloniaProperty.Register<HistoryTreeView, string>(nameof(CurrentLabel), string.Empty);
    /// <summary>Defines the host details template.</summary>
    public static readonly StyledProperty<IDataTemplate?> DetailsTemplateProperty =
        AvaloniaProperty.Register<HistoryTreeView, IDataTemplate?>(nameof(DetailsTemplate));

    // The UI thread publishes one admitted snapshot. Visual rows are derived from it.
    private IReadOnlyList<HistoryEntry> _entries = Array.Empty<HistoryEntry>();

    /// <summary>Gets or sets newest-first entries. Assignment takes a private snapshot.</summary>
    public IReadOnlyList<HistoryEntry> Entries
    {
        get => _entries;
        set => SetAndRaise(EntriesProperty, ref _entries, Snapshot(value));
    }
    /// <summary>Gets or sets the entry in effect, or null.</summary>
    public string? CurrentId
    {
        get => GetValue(CurrentIdProperty);
        set => SetValue(CurrentIdProperty, value);
    }
    /// <summary>Gets or sets host-localized text appended to the current row's accessible title.</summary>
    public string CurrentLabel
    {
        get => GetValue(CurrentLabelProperty);
        set => SetValue(CurrentLabelProperty, value);
    }
    /// <summary>Gets or sets the template receiving each entry's Details object.</summary>
    public IDataTemplate? DetailsTemplate
    {
        get => GetValue(DetailsTemplateProperty);
        set => SetValue(DetailsTemplateProperty, value);
    }

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == EntriesProperty) Rebuild();
        if (change.Property == CurrentIdProperty || change.Property == CurrentLabelProperty || change.Property == DetailsTemplateProperty)
            UpdateRows();
    }

    private static ReadOnlyCollection<HistoryEntry> Snapshot(IReadOnlyList<HistoryEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        HistoryEntry[] copy = entries.ToArray();
        if (copy.Any(entry => entry is null)) throw new ArgumentException("Entries cannot contain null.", nameof(entries));
        HistoryLayout.Create(copy.Select(entry => new HistoryNode(entry.Id, entry.ParentId)).ToArray());
        return Array.AsReadOnly(copy);
    }

    private void Rebuild()
    {
        IReadOnlyList<HistoryRowLayout> layout = HistoryLayout.Create(
            Entries.Select(entry => new HistoryNode(entry.Id, entry.ParentId)).ToArray());
        int columns = layout.SelectMany(row => row.PassingLanes.Concat(row.JoiningLanes).Append(row.Lane)).DefaultIfEmpty(0).Max() + 1;
        var rows = new StackPanel();
        for (int index = 0; index < Entries.Count; index++)
        {
            HistoryEntry entry = Entries[index];
            var header = new DockPanel { IsHitTestVisible = false };
            var meta = new TextBlock { Text = entry.Meta, VerticalAlignment = VerticalAlignment.Center };
            meta.Classes.Add("historyMeta");
            DockPanel.SetDock(meta, Dock.Right);
            header.Children.Add(meta);
            header.Children.Add(new TextBlock { Text = entry.Title, VerticalAlignment = VerticalAlignment.Center });
            var expander = new Expander { Header = header, Content = entry.Details };
            expander.Classes.Add("flat");
            expander.Classes.Add("historyRow");
            var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
            grid.Children.Add(new HistoryLines(layout[index], columns));
            Grid.SetColumn(expander, 1);
            grid.Children.Add(expander);
            rows.Children.Add(grid);
        }

        Content = rows;
        UpdateRows();
    }

    private void UpdateRows()
    {
        if (Content is not StackPanel rows) return;
        for (int index = 0; index < rows.Children.Count; index++)
        {
            var grid = (Grid)rows.Children[index];
            var lines = (HistoryLines)grid.Children[0];
            var expander = (Expander)grid.Children[1];
            HistoryEntry entry = Entries[index];
            bool current = string.Equals(entry.Id, CurrentId, StringComparison.Ordinal);
            lines.IsCurrent = current;
            expander.ContentTemplate = DetailsTemplate;
            string name = current ? $"{entry.Title} {CurrentLabel}".TrimEnd() : entry.Title;
            AutomationProperties.SetName(grid, name);
            AutomationProperties.SetName(expander, name);
        }
    }
}
