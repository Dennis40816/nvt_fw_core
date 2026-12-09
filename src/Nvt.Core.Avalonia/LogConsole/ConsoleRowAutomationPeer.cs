// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;

using Nvt.Core.LogConsole;

namespace Nvt.Core.Avalonia.LogConsole;

internal sealed class ConsoleRowAutomationPeer : ConsoleGatedAutomationPeer, ISelectionItemProvider, IExpandCollapseProvider
{
    private readonly ConsoleRowPresenter _presenter;
    // UI thread only. Previous delivered values exist solely to suppress duplicate automation notifications.
    private Observation _observed;
    internal ConsoleRowAutomationPeer(ConsoleRowPresenter presenter) : base(presenter)
    {
        _presenter = presenter;
        _observed = Observe();
    }
    private ConsoleRowPresenter.RowInput? Input => _presenter.AutomationInput;
    private protected override bool IsAvailable => Input is not null;
    internal int PositionInSet => Input is { } input ? input.Index + 1 : 0;
    internal int SizeOfSet => Input?.View.Projection?.Rows.Length ?? 0;
    public bool IsSelected => Input is { } input && ConsoleRowSelection.Contains(input.Row, input.View.ViewState);
    public ISelectionProvider? SelectionContainer => Input is { } input
        ? CreatePeerForElement(input.View)?.GetProvider<ISelectionProvider>() : null;
    private bool CanExpand => Input is not null && _presenter.MessageText.Truncated;
    public ExpandCollapseState ExpandCollapseState => Input is { } input && CanExpand
        ? input.View.ViewState.ExpandedIds.Contains(input.Row.Id) ? ExpandCollapseState.Expanded : ExpandCollapseState.Collapsed
        : ExpandCollapseState.LeafNode;
    public bool ShowsMenu => false;
    protected override AutomationControlType GetAutomationControlTypeCore()
        => IsAvailable ? AutomationControlType.ListItem : AutomationControlType.Custom;
    protected override string GetNameCore() => Input is { } input
        ? ConsoleRowName.Build(input, _presenter.MessageText.Presentation?.Text ?? string.Empty) : string.Empty;
    protected override AutomationPeer? GetParentCore() => Input is { } input ? CreatePeerForElement(input.View) : null;
    protected override IReadOnlyList<AutomationPeer> GetOrCreateChildrenCore() => [];
    protected override object? GetProviderCore(Type providerType)
        => IsAvailable && (providerType == typeof(ISelectionItemProvider)
            || providerType == typeof(IExpandCollapseProvider) && CanExpand) ? this : null;
    public void Select() => Interact(ConsoleSelectionAction.Replace);
    public void AddToSelection() => Interact(ConsoleSelectionAction.Add);
    public void RemoveFromSelection() => Interact(ConsoleSelectionAction.Remove);
    public void Expand() { if (CanExpand && ExpandCollapseState != ExpandCollapseState.Expanded) Interact(ConsoleSelectionAction.Preserve, true); }
    public void Collapse() { if (CanExpand && ExpandCollapseState != ExpandCollapseState.Collapsed) Interact(ConsoleSelectionAction.Preserve, false); }
    private void Interact(ConsoleSelectionAction selection, bool? expanded = null)
    {
        if (Input is { } input) input.View.RowInteraction?.Automate(input.Row, selection, expanded);
    }
    private Observation Observe() => new(GetNameCore(), IsSelected, ExpandCollapseState);
    internal void Refresh()
    {
        var previous = _observed;
        var current = Observe();
        _observed = current;
        if (!string.Equals(previous.Name, current.Name, StringComparison.Ordinal))
            RaisePropertyChangedEvent(AutomationElementIdentifiers.NameProperty, previous.Name, current.Name);
        if (previous.Selected != current.Selected)
            RaisePropertyChangedEvent(SelectionItemPatternIdentifiers.IsSelectedProperty, previous.Selected, current.Selected);
        if (previous.Expanded != current.Expanded)
            RaisePropertyChangedEvent(ExpandCollapsePatternIdentifiers.ExpandCollapseStateProperty, previous.Expanded, current.Expanded);
    }
    private sealed record Observation(string Name, bool Selected, ExpandCollapseState Expanded);
}
