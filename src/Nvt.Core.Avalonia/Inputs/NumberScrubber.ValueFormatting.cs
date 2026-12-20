// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Markup.Xaml;
using Nvt.Core.Inputs;

namespace Nvt.Core.Avalonia.Inputs;

/// <summary>A decimal input with live text updates, wheel steps and a draggable border.</summary>
public sealed partial class NumberScrubber
{
    private void CommitText()
    {
        ApplyTextToValue();
        UpdateTextFromValue(force: true);
    }

    private void ApplyTextToValue()
    {
        if (_inputBox is null)
        {
            return;
        }

        if (DecimalInputRules.TryParseText(_inputBox.Text, SmallChange, SnapToStep,
            Minimum, Maximum, out var value))
        {
            SetCurrentValue(ValueProperty, value);
        }
    }

    private void UpdateTextFromValue(bool force)
    {
        if (_inputBox is null)
        {
            return;
        }

        if (_isEditing && !force)
        {
            return;
        }

        if (IsMixed)
        {
            if (_inputBox.Text != "*")
            {
                _inputBox.Text = "*";
            }

            return;
        }

        var formatted = DecimalInputRules.Format(Value, FormatString);
        if (_inputBox.Text != formatted)
        {
            _inputBox.Text = formatted;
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
