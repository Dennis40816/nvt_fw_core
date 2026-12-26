// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Path = Avalonia.Controls.Shapes.Path;

namespace Nvt.Core.Avalonia.Dialogs;

/// <summary>Names a button of a <see cref="ConfirmDialog"/>.</summary>
public enum ConfirmDialogButton
{
    /// <summary>The affirmative button.</summary>
    Confirm,

    /// <summary>The cancel button.</summary>
    Cancel,
}

/// <summary>A modal confirmation prompt that returns true for Confirm, false for Cancel and no result for a dismissal.</summary>
public sealed partial class ConfirmDialog : Window
{
    private SelectableTextBlock? _titleText;
    private SelectableTextBlock? _messageText;
    private Button? _confirmButton;
    private Button? _cancelButton;
    private SelectableTextBlock? _confirmButtonText;
    private SelectableTextBlock? _cancelButtonText;
    private Path? _cancelIcon;
    private SelectableTextBlock? _consequencesText;
    private SelectableTextBlock? _nextStartText;
    private Border? _nextStartSection;
    private Button? _dismissButton;

    /// <summary>Initializes a new instance of the <see cref="ConfirmDialog"/> class for XAML loading.</summary>
    public ConfirmDialog() => InitializeComponent();

    /// <summary>Initializes a new instance of the <see cref="ConfirmDialog"/> class with supplied content.</summary>
    /// <param name="title">The selectable title text.</param>
    /// <param name="message">The selectable message text.</param>
    /// <param name="confirmText">The affirmative button text.</param>
    /// <param name="cancelText">The cancel button text.</param>
    /// <param name="emphasizeCancel">Whether to add the danger class and display the cancel icon.</param>
    /// <param name="confirmTip">The affirmative button tooltip, or null for no tooltip.</param>
    /// <param name="cancelTip">The cancel button tooltip, or null for no tooltip.</param>
    public ConfirmDialog(string title, string message, string confirmText, string cancelText,
        bool emphasizeCancel = false, string? confirmTip = null, string? cancelTip = null) : this()
    {
        _titleText!.Text = title;
        _messageText!.Text = message;
        _confirmButtonText!.Text = confirmText;
        _cancelButtonText!.Text = cancelText;
        ToolTip.SetTip(_confirmButton!, confirmTip);
        ToolTip.SetTip(_cancelButton!, cancelTip);
        if (emphasizeCancel)
        {
            _cancelButton!.Classes.Remove("actionNeutral");
            _cancelButton.Classes.Add("actionDanger");
            _cancelIcon!.IsVisible = true;
        }
    }

    /// <summary>
    /// Gets or sets the default button, which Enter runs unless another button has keyboard focus.
    /// The default button is the rightmost one. The initial value is <see cref="ConfirmDialogButton.Confirm"/>.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not a <see cref="ConfirmDialogButton"/> member.</exception>
    public ConfirmDialogButton DefaultButton
    {
        get => _cancelButton!.IsDefault ? ConfirmDialogButton.Cancel : ConfirmDialogButton.Confirm;
        set
        {
            if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value));
            _confirmButton!.IsDefault = value == ConfirmDialogButton.Confirm;
            _cancelButton!.IsDefault = value == ConfirmDialogButton.Cancel;
            ArrangeActions();
        }
    }

    /// <summary>Gets or sets text below the message that states the consequence; null or white space shows nothing.</summary>
    /// <remarks>Shown text makes the window 440 wide, up to 480 high. Clearing the text later keeps the width.</remarks>
    public string? ConsequenceText
    {
        get => _consequencesText!.Text;
        set => ShowDetail(_consequencesText!, _consequencesText!, value);
    }

    /// <summary>Gets or sets a boxed warning about a change at the next start; null or white space shows nothing.</summary>
    /// <remarks>Shown text sizes the window as <see cref="ConsequenceText"/> does.</remarks>
    public string? NextStartMessage
    {
        get => _nextStartText!.Text;
        set => ShowDetail(_nextStartText!, _nextStartSection!, value);
    }

    /// <summary>Gets or sets the text of a third button that leaves the choice open; null or white space shows none.</summary>
    /// <remarks>The button and Escape close without a result, so <c>ShowDialog&lt;bool?&gt;</c> returns null. The window then
    /// has the <see cref="ConsequenceText"/> size, and Cancel moves to the left edge unless it is the default button.</remarks>
    public string? DismissText
    {
        get => _dismissButton!.Content as string;
        set
        {
            _dismissButton!.Content = value;
            _dismissButton.IsVisible = _dismissButton.IsCancel = !string.IsNullOrWhiteSpace(value);
            ArrangeActions();
            if (_dismissButton.IsVisible) ConfirmDialogLayout.FitDetails(this);
        }
    }

    /// <summary>Sets the tooltip text for the <see cref="DismissText"/> button. The getter returns the tip
    /// only if it is a string. It returns null when the tip is absent or <c>ToolTipTextWrapping</c> has
    /// converted it to a control.</summary>
    public string? DismissTip
    {
        get => ToolTip.GetTip(_dismissButton!) as string;
        set => ToolTip.SetTip(_dismissButton!, value);
    }

    private void ArrangeActions() => ConfirmDialogLayout.ArrangeActions(
        this.FindControl<Panel>("LeadingActions")!, this.FindControl<Panel>("Actions")!,
        _confirmButton!, _cancelButton!, _dismissButton!);

    private void ShowDetail(SelectableTextBlock text, Control section, string? value)
    {
        text.Text = value;
        section.IsVisible = !string.IsNullOrWhiteSpace(value);
        if (section.IsVisible) ConfirmDialogLayout.FitDetails(this);
    }

    private void InitializeComponent()
    {
        AvaloniaXamlLoader.Load(this);
        _titleText = this.FindControl<SelectableTextBlock>("TitleText");
        _messageText = this.FindControl<SelectableTextBlock>("MessageText");
        _confirmButton = this.FindControl<Button>("ConfirmButton");
        _cancelButton = this.FindControl<Button>("CancelButton");
        _confirmButtonText = this.FindControl<SelectableTextBlock>("ConfirmButtonText");
        _cancelButtonText = this.FindControl<SelectableTextBlock>("CancelButtonText");
        _cancelIcon = this.FindControl<Path>("CancelIcon");
        _consequencesText = this.FindControl<SelectableTextBlock>("ConsequencesText");
        _nextStartText = this.FindControl<SelectableTextBlock>("NextStartText");
        _nextStartSection = this.FindControl<Border>("NextStartSection");
        _dismissButton = this.FindControl<Button>("DismissButton");
    }

    private void ConfirmButtonClick(object? sender, RoutedEventArgs e) => Close(true);

    private void CancelButtonClick(object? sender, RoutedEventArgs e) => Close(false);

    private void DismissButtonClick(object? sender, RoutedEventArgs e) => Close();
}
