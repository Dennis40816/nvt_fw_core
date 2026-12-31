// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Nvt.Core.Avalonia.Inputs;

/// <summary>A decimal input with live text updates, wheel steps and a draggable border.</summary>
public sealed partial class NumberScrubber
{
    private void AttachControls()
    {
        _rootBorder = this.FindControl<Border>("RootBorder");
        _scrubArea = this.FindControl<Border>("ScrubArea");
        _inputBox = this.FindControl<TextBox>("InputBox");

        if (_inputBox is null || _scrubArea is null)
        {
            return;
        }

        // The text box takes the focus, so a screen reader needs the name that the host gave to this control.
        _inputBox.Bind(AutomationProperties.NameProperty, this.GetObservable(AutomationProperties.NameProperty));
        _inputBox.GotFocus += OnInputFocus;
        _inputBox.LostFocus += OnInputLostFocus;
        _inputBox.KeyDown += OnInputKeyDown;
        _inputBox.TextChanged += OnInputTextChanged;

        _scrubArea.PointerPressed += OnScrubAreaPointerPressed;
        _scrubArea.PointerMoved += OnScrubAreaPointerMoved;
        _scrubArea.PointerReleased += OnScrubAreaPointerReleased;
        _scrubArea.PointerCaptureLost += OnScrubAreaPointerCaptureLost;

        UpdateReadOnlyState();
        UpdateScrubHint();
        UpdateTextFromValue(force: true);
    }

    private void UpdateScrubHint()
    {
        if (_scrubArea is not null)
        {
            ToolTip.SetTip(_scrubArea, string.IsNullOrEmpty(ScrubHint) ? null : ScrubHint);
        }
    }

    private void UpdateReadOnlyState()
    {
        if (_inputBox is null)
        {
            return;
        }

        _inputBox.IsReadOnly = IsReadOnly;
        if (_scrubArea is not null)
        {
            _scrubArea.IsHitTestVisible = !IsReadOnly;
        }
    }

    private void OnInputFocus(object? sender, FocusChangedEventArgs e)
    {
        _isEditing = true;
        if (IsMixed && _inputBox is not null)
        {
            _inputBox.Text = string.Empty;
        }

        SetFocused(true);
    }

    private void OnInputLostFocus(object? sender, RoutedEventArgs e)
    {
        CommitText();
        _isEditing = false;
        SetFocused(_scrubSession is not null);
        UpdateTextFromValue(force: true);
    }

    private void OnInputKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            CommitText();
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Escape)
        {
            UpdateTextFromValue(force: true);
            e.Handled = true;
        }
    }

    private void OnInputTextChanged(object? sender, TextChangedEventArgs e)
    {
        // Wheel and drag already rounded the step count. Parsing the display would round the value again.
        if (!_isEditing || ((IsReadOnly || _showingSnappedAdjustment) && _inputBox?.Text == _writtenText))
        {
            return;
        }

        _showingSnappedAdjustment = false;
        ApplyTextToValue();
    }

    private void OnPointerWheelChanged(object? sender, PointerWheelEventArgs e)
    {
        if (IsReadOnly)
        {
            return;
        }

        if (RequireAltForWheel && !e.KeyModifiers.HasFlag(KeyModifiers.Alt))
        {
            return;
        }

        if (e.Delta.Y == 0)
        {
            return;
        }

        StepBy((decimal)e.Delta.Y);
        e.Handled = true;
    }
}
