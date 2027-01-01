// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Markup.Xaml;
using Nvt.Core.Inputs;

namespace Nvt.Core.Avalonia.Inputs;

/// <summary>A decimal input with live text updates, wheel steps and a draggable border.</summary>
public sealed partial class NumberScrubber
{
    // The last text the control itself put in the box; a queued change can show it after Value has moved on.
    private string? _writtenText;
    private bool _showingSnappedAdjustment;

    private string DisplayText => IsMixed ? "*" : DecimalInputRules.Format(Value, FormatString);

    private void CommitText()
    {
        // Text the user never changed can be older than the bound value, so do not write it back.
        if (!IsReadOnly && _inputBox?.Text != _writtenText)
        {
            ApplyTextToValue();
        }

        UpdateTextFromValue(force: true);
    }

    private void ApplyTextToValue()
    {
        _wheelRemainder = 0m;
        if (DecimalInputRules.TryParseText(_inputBox?.Text, SmallChange, SnapToStep,
            Minimum, Maximum, out decimal value))
        {
            SetCurrentValue(ValueProperty, value);
        }
    }

    private void UpdateTextFromValue(bool force)
    {
        if (_inputBox is null || (_isEditing && !force))
        {
            return;
        }

        _writtenText = DisplayText;
        if (_inputBox.Text != _writtenText)
        {
            _showingSnappedAdjustment = false;
            _inputBox.Text = _writtenText;
        }
    }

    private void SetFocused(bool focused)
    {
        _rootBorder?.Classes.Set("focused", focused);
        // Pointer capture is not a selector state; expose it only to the private body styles.
        _rootBorder?.Classes.Set("scrubbing", _scrubSession is not null);
    }

    private void InitializeComponent()
    {
        AvaloniaXamlLoader.Load(this);
    }
}
