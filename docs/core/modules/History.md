[English](History.md) | [Traditional Chinese](History.zh-TW.md)

# History

History draws a newest-first modification record with independent disclosure rows.
It is a new Core module. It has no source-tool parent and no zero-difference baseline.
No tool adoption or released Core version is recorded yet.

## Use

`Nvt.Core.History.HistoryLayout.Create` takes an `IReadOnlyList<HistoryNode>`.
Each node has an `Id` and an optional older `ParentId`. Identifiers are case-sensitive.
The result is immutable. Each row has a `Lane`, `Up`, `Down`, `PassingLanes` and `JoiningLanes`.
Up connects the top edge to the node. Down connects the node to the bottom edge.
Passing lanes connect both edges. Joining child lanes enter from the top and end at the node.
A linear history uses one lane. Free lanes are reused from the left.
A missing parent keeps its lane open through the bottom of the supplied history.
Empty or duplicate identifiers, self parents and newer parents throw `ArgumentException`.
Empty parent identifiers and null nodes are also rejected.

Load Theme tokens and font roles as described in [Theme](Theme.md).
The view requires these two styles after Fluent. Without them the lines have no size:

```xml
<StyleInclude Source="avares://Nvt.Core.Avalonia/Theme/ExpanderStyles.axaml" />
<StyleInclude Source="avares://Nvt.Core.Avalonia/History/HistoryStyles.axaml" />
```

```csharp
var tree = new HistoryTreeView
{
    Entries = new HistoryEntry[]
    {
        new("edit-2", "edit-1", "Adjusted settings", "Already formatted time", details),
        new("edit-1", null, "Initial settings", "Earlier time", earlierDetails),
    },
    CurrentId = "edit-2",
    CurrentLabel = labels.Current,
    DetailsTemplate = detailsTemplate,
};
var scroll = new ScrollViewer { Content = tree, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto };
```

`HistoryTreeView` is in `Nvt.Core.Avalonia.History`.
`HistoryEntry` is UI-independent data in `Nvt.Core.History`, alongside `HistoryNode`.
The details template receives the entry's `Details` object.
Click a header, or press Enter or Space while it is focused, to toggle that row.
Rows open independently. Connections span the full expanded row height.
A line that joins a node leaves a gap where it crosses a branch that does not end there.
The current entry has a filled node. Other nodes have hollow outlines.
Each row's accessible name contains its title. The current row also includes `CurrentLabel`.
There is no built-in UI language text. Supply a nonempty localized `CurrentLabel` when setting `CurrentId`.

## Host responsibilities

Supply entries in newest-first order. Format times and short meta text before assignment.
Put the control in a host ScrollViewer. Provide actions as buttons inside the details template.
Choose the entry in effect. A current identifier absent from the list marks no row.
Persist, filter and load records in the host.
Use the Theme surface under the control. Lines and both node shapes use `NfcTextSecondaryBrush`.
The existing palette contrast table checks those roles at 3:1 in both themes.
Sizes use `Nvt.History.LaneWidth`, `Nvt.History.NodeSize` and `Nvt.History.LineThickness`.
Header height comes from the shared Expander theme.
The keyboard focus ring sits inside the header, because rows touch each other.

## State and limits

Set properties on the UI thread. Entries assignment takes a private read-only snapshot.
Replace the whole list to recompute layout. In-place changes are not observed.
Replacing entries closes all rows. Changing the current id, label or template preserves expansion.
The entries and current id are the facts. Row layout and node appearance are derived.
Each Expander owns its open state until the rows are replaced. No second expansion store is kept.

Only one parent is supported. There are no merges, virtualization, search, selection, dragging
or branch colors. The history lines do not animate; each row keeps the shared Expander transitions.
Every open branch takes one lane of `Nvt.History.LaneWidth`, and the view does not limit lanes.
A history with many branches needs horizontal scrolling in the host.
This module defines no product schema or storage format.
