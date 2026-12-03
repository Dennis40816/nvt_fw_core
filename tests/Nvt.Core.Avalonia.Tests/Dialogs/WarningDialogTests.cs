// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Nvt.Core.Avalonia.Dialogs;
using Xunit;
using Path = Avalonia.Controls.Shapes.Path;

namespace Nvt.Core.Avalonia.Tests.Dialogs;

/// <summary>Ports NFH's warning-content evidence and characterizes the extracted window lifecycle.</summary>
public sealed class WarningDialogTests
{
    /// <summary>Supplied title and message remain selectable, including empty and multiline content.</summary>
    [AvaloniaTheory]
    [InlineData("Warning", "Please check this change.")]
    [InlineData("", "")]
    [InlineData("警告", "第一行\nSecond line")]
    public void SuppliedTextAppears(string title, string message)
    {
        var dialog = new WarningDialog(title, message);
        try
        {
            dialog.Show();
            UiTestDispatcher.Capture(dialog).RunJobs();
            Assert.DoesNotContain(dialog.GetVisualDescendants().OfType<Control>().Prepend(dialog),
                control => control.Classes.Contains(":focus-visible"));
            Assert.Equal(title, dialog.FindControl<SelectableTextBlock>("TitleText")!.Text);
            Assert.Equal(message, dialog.FindControl<SelectableTextBlock>("MessageText")!.Text);
            Assert.Equal(TextWrapping.Wrap, dialog.FindControl<SelectableTextBlock>("MessageText")!.TextWrapping);
        }
        finally { dialog.Close(); }
    }

    /// <summary>Ports only the title and message assertions from NFH's missing-DXF warning case.</summary>
    [AvaloniaFact]
    public void MissingDxfWarningRetainsSourceContent()
    {
        var dialog = new WarningDialog("DXF not loaded",
            "Export DXF image requires an imported DXF.\nPlease load a DXF file first.");
        try
        {
            Assert.Equal("DXF not loaded", dialog.FindControl<SelectableTextBlock>("TitleText")!.Text);
            Assert.Contains("requires an imported DXF", dialog.FindControl<SelectableTextBlock>("MessageText")!.Text,
                StringComparison.Ordinal);
        }
        finally { dialog.Close(); }
    }

    /// <summary>OK closes the window and completes the owner's actual modal task without a result.</summary>
    [AvaloniaFact]
    public async Task OkClosesModalDialog()
    {
        var owner = new Window();
        var dialog = new WarningDialog("Warning", "Please check this change.");
        bool closed = false;
        dialog.Closed += (_, _) => closed = true;
        try
        {
            owner.Show();
            Task result = dialog.ShowDialog(owner);
            Assert.False(result.IsCompleted);
            Assert.Same(owner, dialog.Owner);
            UiTestDispatcher.Capture(dialog).RunJobs();
            Assert.DoesNotContain(dialog.GetVisualDescendants().OfType<Control>().Prepend(dialog),
                control => control.Classes.Contains(":focus-visible"));
            Button ok = dialog.FindControl<Button>("OkButton")!;
            Assert.Equal("OK", ok.Content);
            ok.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.True(result.IsCompleted);
            await result;
            Assert.True(closed);
            Assert.False(dialog.IsVisible);
        }
        finally
        {
            dialog.Close();
            owner.Close();
        }
    }

    /// <summary>OK is the default button, so Enter closes the modal window, and its label is stronger.</summary>
    [AvaloniaFact]
    public async Task EnterClosesModalDialog()
    {
        var owner = new Window();
        var dialog = new WarningDialog("Warning", "Please check this change.");
        var buttons = new Uri("avares://Nvt.Core.Avalonia/Theme/ButtonStyles.axaml");
        dialog.Styles.Add(new StyleInclude(buttons) { Source = buttons });
        try
        {
            owner.Show();
            Task result = dialog.ShowDialog(owner);
            UiTestDispatcher.Capture(dialog).RunJobs();
            Button ok = dialog.FindControl<Button>("OkButton")!;
            Assert.True(ok.IsDefault);
            TextBlock label = Assert.Single(ok.GetVisualDescendants().OfType<TextBlock>());
            Assert.Equal(FontWeight.SemiBold, label.FontWeight);
            Assert.True(FontManager.Current.TryGetGlyphTypeface(
                new Typeface(label.FontFamily, weight: label.FontWeight), out GlyphTypeface? face));
            Assert.Equal(FontWeight.SemiBold, face.Weight);
            Assert.Equal(FontSimulations.None, face.PlatformTypeface.FontSimulations);
            Assert.False(result.IsCompleted);
            dialog.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
            Assert.True(result.IsCompleted);
            await result;
            Assert.False(dialog.IsVisible);
        }
        finally
        {
            dialog.Close();
            owner.Close();
        }
    }

    /// <summary>The XAML-loader constructor retains empty content, OK, and the frozen window settings.</summary>
    [AvaloniaFact]
    public void ParameterlessConstructorPreservesWindowSettings()
    {
        var dialog = new WarningDialog();
        try
        {
            Assert.True(string.IsNullOrEmpty(dialog.FindControl<SelectableTextBlock>("TitleText")!.Text));
            Assert.True(string.IsNullOrEmpty(dialog.FindControl<SelectableTextBlock>("MessageText")!.Text));
            Assert.Equal("OK", dialog.FindControl<Button>("OkButton")!.Content);
            Assert.Equal(360, dialog.Width);
            Assert.Equal(170, dialog.Height);
            Assert.False(dialog.CanResize);
            Assert.Equal(WindowStartupLocation.CenterOwner, dialog.WindowStartupLocation);
            Assert.Equal(new Thickness(16), Assert.IsType<Border>(dialog.Content).Padding);
            Assert.Equal(15, dialog.FindControl<SelectableTextBlock>("TitleText")!.FontSize);
            Assert.Equal(new Thickness(0, 8, 0, 0), dialog.FindControl<SelectableTextBlock>("MessageText")!.Margin);
        }
        finally { dialog.Close(); }
    }

    /// <summary>The literal warning vector uses the mapped warning brush in either theme.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void WarningVectorUsesMappedBrush(bool dark)
    {
        var dialog = new WarningDialog("Warning", "Please check this change.")
        {
            RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light,
        };
        var buttons = new Uri("avares://Nvt.Core.Avalonia/Theme/ButtonStyles.axaml");
        dialog.Styles.Add(new StyleInclude(buttons) { Source = buttons });
        try
        {
            dialog.Show();
            Grid grid = Assert.IsType<Grid>(Assert.IsType<Border>(dialog.Content).Child);
            StackPanel titleRow = Assert.IsType<StackPanel>(grid.Children[0]);
            Path icon = Assert.IsType<Path>(titleRow.Children[0]);
            Assert.Equal(8, titleRow.Spacing);
            Assert.Equal(20, icon.Width);
            Assert.Equal(20, icon.Height);
            Assert.Equal(Stretch.Uniform, icon.Stretch);
            Assert.NotNull(icon.Data);
            Assert.True(icon.Data.Bounds.Width > 0);
            Assert.True(Application.Current!.TryGetResource("NfcWarningAccentStrongBrush", dialog.ActualThemeVariant, out object? warning));
            Assert.Same(warning, icon.Stroke);
            Assert.Equal(PenLineCap.Round, icon.StrokeLineCap);
            Assert.True(Application.Current!.TryGetResource("NfcSurfaceBrush", dialog.ActualThemeVariant, out object? surface));
            Assert.Same(surface, dialog.Background);
            Button ok = dialog.FindControl<Button>("OkButton")!;
            Assert.Contains("actionPrimary", ok.Classes);
            Assert.Equal(32, ok.Height);
            Assert.Equal(new Thickness(14, 0), ok.Padding);
            Assert.Equal(new CornerRadius(999), ok.CornerRadius);
            Assert.True(Application.Current.TryGetResource("Nvt.Button.Accent.RestBrush", dialog.ActualThemeVariant, out object? accent));
            Assert.Same(accent, ok.Background);
            TextBlock label = Assert.Single(ok.GetVisualDescendants().OfType<TextBlock>());
            Assert.Equal(TextWrapping.NoWrap, label.TextWrapping);
            Assert.Equal(TextTrimming.CharacterEllipsis, label.TextTrimming);
            Assert.Equal(1, label.MaxLines);
        }
        finally { dialog.Close(); }
    }
}
