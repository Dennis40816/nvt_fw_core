// Copyright (c) 2026 Dennis Liu
// SPDX-License-Identifier: MIT

using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Media;
using Avalonia.Utilities;
using Nvt.Core.Theming;

namespace Nvt.Core.Avalonia.Theme;

// DynamicResource accepts brush sources, but cannot convert those brushes to Color.
// Keep token values as SolidColorBrush and let Avalonia own resource scope and theme lookup.
internal sealed class AccentBrush : AvaloniaObject
{
    public static readonly AttachedProperty<ISolidColorBrush?> FromProperty =
        AvaloniaProperty.RegisterAttached<AccentBrush, SolidColorBrush, ISolidColorBrush?>("From");

    public static readonly AttachedProperty<ISolidColorBrush?> ToProperty =
        AvaloniaProperty.RegisterAttached<AccentBrush, SolidColorBrush, ISolidColorBrush?>("To");

    public static readonly AttachedProperty<double> AmountProperty =
        AvaloniaProperty.RegisterAttached<AccentBrush, SolidColorBrush, double>("Amount");

    public static readonly AttachedProperty<bool> TransparentProperty =
        AvaloniaProperty.RegisterAttached<AccentBrush, SolidColorBrush, bool>("Transparent");

    public static readonly AttachedProperty<Color?> TintProperty =
        AvaloniaProperty.RegisterAttached<AccentBrush, SolidColorBrush, Color?>("Tint");

    public static readonly AttachedProperty<ISolidColorBrush?> AgainstProperty =
        AvaloniaProperty.RegisterAttached<AccentBrush, SolidColorBrush, ISolidColorBrush?>("Against");

    public static readonly AttachedProperty<double> MinimumRatioProperty =
        AvaloniaProperty.RegisterAttached<AccentBrush, SolidColorBrush, double>("MinimumRatio", 1);

    public static readonly AttachedProperty<ISolidColorBrush?> DefaultSeedProperty =
        AvaloniaProperty.RegisterAttached<AccentBrush, SolidColorBrush, ISolidColorBrush?>("DefaultSeed");

    public static readonly AttachedProperty<Color?> DefaultColorProperty =
        AvaloniaProperty.RegisterAttached<AccentBrush, SolidColorBrush, Color?>("DefaultColor");

    private static readonly ConditionalWeakTable<SolidColorBrush, SourceObserver> _observers = new();

    static AccentBrush()
    {
        DefaultSeedProperty.Changed.AddClassHandler<SolidColorBrush>((brush, args) =>
        {
            _observers.GetValue(brush, target => new SourceObserver(target)).DefaultSeed = args.GetNewValue<ISolidColorBrush?>()?.Color;
            Update(brush);
        });
        DefaultColorProperty.Changed.AddClassHandler<SolidColorBrush>((brush, _) => Update(brush));
        FromProperty.Changed.AddClassHandler<SolidColorBrush>(SourceChanged);
        ToProperty.Changed.AddClassHandler<SolidColorBrush>(SourceChanged);
        AgainstProperty.Changed.AddClassHandler<SolidColorBrush>(SourceChanged);
        TintProperty.Changed.AddClassHandler<SolidColorBrush>((brush, _) => Update(brush));
        MinimumRatioProperty.Changed.AddClassHandler<SolidColorBrush>((brush, _) => Update(brush));
        AmountProperty.Changed.AddClassHandler<SolidColorBrush>((brush, _) => Update(brush));
        TransparentProperty.Changed.AddClassHandler<SolidColorBrush>((brush, _) => Update(brush));
    }

    public static ISolidColorBrush? GetFrom(SolidColorBrush brush) => brush.GetValue(FromProperty);

    public static void SetFrom(SolidColorBrush brush, ISolidColorBrush? value) => brush.SetValue(FromProperty, value);

    public static ISolidColorBrush? GetTo(SolidColorBrush brush) => brush.GetValue(ToProperty);

    public static void SetTo(SolidColorBrush brush, ISolidColorBrush? value) => brush.SetValue(ToProperty, value);

    public static double GetAmount(SolidColorBrush brush) => brush.GetValue(AmountProperty);

    public static void SetAmount(SolidColorBrush brush, double value) => brush.SetValue(AmountProperty, value);

    public static bool GetTransparent(SolidColorBrush brush) => brush.GetValue(TransparentProperty);

    public static void SetTransparent(SolidColorBrush brush, bool value) => brush.SetValue(TransparentProperty, value);

    public static Color? GetTint(SolidColorBrush brush) => brush.GetValue(TintProperty);

    public static void SetTint(SolidColorBrush brush, Color? value) => brush.SetValue(TintProperty, value);

    public static ISolidColorBrush? GetAgainst(SolidColorBrush brush) => brush.GetValue(AgainstProperty);

    public static void SetAgainst(SolidColorBrush brush, ISolidColorBrush? value) => brush.SetValue(AgainstProperty, value);

    public static double GetMinimumRatio(SolidColorBrush brush) => brush.GetValue(MinimumRatioProperty);

    public static void SetMinimumRatio(SolidColorBrush brush, double value) => brush.SetValue(MinimumRatioProperty, value);

    public static ISolidColorBrush? GetDefaultSeed(SolidColorBrush brush) => brush.GetValue(DefaultSeedProperty);
    public static void SetDefaultSeed(SolidColorBrush brush, ISolidColorBrush? value) => brush.SetValue(DefaultSeedProperty, value);

    public static Color? GetDefaultColor(SolidColorBrush brush) => brush.GetValue(DefaultColorProperty);
    public static void SetDefaultColor(SolidColorBrush brush, Color? value) => brush.SetValue(DefaultColorProperty, value);

    private static void SourceChanged(SolidColorBrush brush, AvaloniaPropertyChangedEventArgs change)
    {
        SourceObserver observer = _observers.GetValue(brush, target => new SourceObserver(target));
        if (change.OldValue is SolidColorBrush old) WeakEvents.AvaloniaPropertyChanged.Unsubscribe(old, observer);
        if (change.NewValue is SolidColorBrush source) WeakEvents.AvaloniaPropertyChanged.Subscribe(source, observer);
        Update(brush);
    }

    // Weak subscriptions let a replaced theme dictionary and its derived brushes be collected.
    private sealed class SourceObserver(SolidColorBrush target) : IWeakEventSubscriber<AvaloniaPropertyChangedEventArgs>
    {
        public Color? DefaultSeed { get; set; }

        public void OnEvent(object? sender, WeakEvent ev, AvaloniaPropertyChangedEventArgs args)
        {
            if (args.Property == SolidColorBrush.ColorProperty || args.Property == SolidColorBrush.OpacityProperty) Update(target);
        }
    }

    private static void Update(SolidColorBrush brush)
    {
        if (GetFrom(brush) is not { } from) return;
        Color color = from.Color;
        if ((GetTo(brush)?.Color ?? GetTint(brush)) is { } to)
        {
            double amount = GetAmount(brush);
            color = Color.FromUInt32(ColorMix.Blend(color.ToUInt32(), to.ToUInt32(), amount));
        }
        if (_observers.TryGetValue(brush, out SourceObserver? observer) && observer.DefaultSeed == from.Color && GetDefaultColor(brush) is { } original)
            color = original;
        if (GetAgainst(brush) is { } background)
            color = Color.FromUInt32(ColorContrast.EnsureRatio(color.ToUInt32(), background.Color.ToUInt32(), GetMinimumRatio(brush)));
        brush.Color = GetTransparent(brush) ? Color.FromArgb(0, color.R, color.G, color.B) : color;
        brush.Opacity = from.Opacity;
    }
}
