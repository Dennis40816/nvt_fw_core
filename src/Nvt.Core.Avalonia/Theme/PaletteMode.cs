// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia;

namespace Nvt.Core.Avalonia.Theme;

// Core styles set Mode from Nvt.Controls.PaletteMode. A palette-only rule then matches the control itself,
// so it can set the label color as well as the fill.
internal sealed class PaletteMode : AvaloniaObject
{
    public static readonly AttachedProperty<string?> ModeProperty =
        AvaloniaProperty.RegisterAttached<PaletteMode, StyledElement, string?>("Mode");

    public static string? GetMode(StyledElement element) => element.GetValue(ModeProperty);

    public static void SetMode(StyledElement element, string? value) => element.SetValue(ModeProperty, value);
}
