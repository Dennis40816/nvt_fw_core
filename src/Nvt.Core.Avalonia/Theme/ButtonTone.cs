// Copyright (c) 2026 Dennis Liu
// SPDX-License-Identifier: MIT

using Avalonia;
using Avalonia.Controls;

namespace Nvt.Core.Avalonia.Theme;

/// <summary>Names the color tone of a button.</summary>
public enum ButtonToneKind
{
    /// <summary>The role class decides the tone. This is the default.</summary>
    Default,

    /// <summary>Uses the application accent.</summary>
    Accent,

    /// <summary>Uses the danger color.</summary>
    Danger,

    /// <summary>Uses the neutral text color.</summary>
    Neutral,
}

/// <summary>Overrides the color tone of one button. Style selectors can match the attached property.</summary>
public static class ButtonTone
{
    /// <summary>Defines the attached tone of a button.</summary>
    public static readonly AttachedProperty<ButtonToneKind> ToneProperty =
        AvaloniaProperty.RegisterAttached<Button, ButtonToneKind>("Tone", typeof(ButtonTone));

    /// <summary>Gets the tone override of a button.</summary>
    /// <param name="button">The button to read.</param>
    /// <returns>The tone override, or <see cref="ButtonToneKind.Default"/> when the role class decides.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="button"/> is null.</exception>
    public static ButtonToneKind GetTone(Button button)
    {
        ArgumentNullException.ThrowIfNull(button);
        return button.GetValue(ToneProperty);
    }

    /// <summary>Sets the tone override of a button.</summary>
    /// <param name="button">The button to change on the UI thread.</param>
    /// <param name="value">The tone, or <see cref="ButtonToneKind.Default"/> to let the role class decide.</param>
    /// <exception cref="ArgumentNullException"><paramref name="button"/> is null.</exception>
    public static void SetTone(Button button, ButtonToneKind value)
    {
        ArgumentNullException.ThrowIfNull(button);
        button.SetValue(ToneProperty, value);
    }
}
