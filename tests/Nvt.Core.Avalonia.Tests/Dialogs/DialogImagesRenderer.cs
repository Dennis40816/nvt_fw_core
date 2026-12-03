// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Nvt.Core.Avalonia.Dialogs;
using Nvt.Core.Hosting;
using Xunit;

namespace Nvt.Core.Avalonia.Tests.Dialogs;

public sealed partial class DialogImagesRenderer
{
    private static readonly string _longMessage = string.Join('\n', Enumerable.Range(1, 24)
        .Select(line => $"Review item {line}: check the selected project before continuing."));
    private static readonly string _longConsequence = string.Join('\n', Enumerable.Range(1, 16)
        .Select(line => $"Consequence {line}: unsaved changes in this project will be removed."));

    /// <summary>Renders scrolling, optional details and every three-button footer state in both themes.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void RenderOptionalContentAndFooters(bool dark)
    {
        string? destination = HostEnvironment.GetVariable("NVT_DIALOG_IMAGES_DIR");
        if (string.IsNullOrWhiteSpace(destination)) return;
        foreach (bool bottom in new[] { false, true })
        {
            string position = bottom ? "bottom" : "top";
            Render(destination, $"confirm-long-{position}", dark,
                () => new ConfirmDialog("Review project changes", _longMessage, "Continue", "Cancel"),
                dialog => Scroll(dialog, bottom));
            Render(destination, $"warning-long-{position}", dark,
                () => new WarningDialog("Review project warnings", _longMessage), dialog => Scroll(dialog, bottom));
            Render(destination, $"confirm-details-long-{position}", dark, () => Details(longContent: true),
                dialog => Scroll(dialog, bottom));
        }
        Render(destination, "confirm-details-short", dark, () => Details(longContent: false));
        foreach (ConfirmDialogButton choice in Enum.GetValues<ConfirmDialogButton>())
        {
            string name = $"confirm-footer-{choice.ToString().ToLowerInvariant()}";
            Render(destination, name, dark, () => Footer(choice));
            Render(destination, $"{name}-focus", dark, () => Footer(choice), dialog =>
                Assert.True(dialog.FindControl<Button>("CancelButton")!.Focus(NavigationMethod.Tab)));
            Render(destination, $"{name}-danger", dark, () => Footer(choice, danger: true));
            Render(destination, $"{name}-long-labels", dark, () => Footer(choice, longLabels: true));
        }
    }

    private static ConfirmDialog Details(bool longContent) => new("Load the selected project?",
        longContent ? _longMessage : "Load the selected project now?", "Load project", "Keep editing")
    {
        ConsequenceText = longContent ? _longConsequence : "Unsaved changes will be removed.",
        NextStartMessage = "At the next start, the application will open the selected project and use its saved settings.",
    };

    private static ConfirmDialog Footer(ConfirmDialogButton choice, bool danger = false, bool longLabels = false) =>
        new("Unsaved project", "Save this project before loading another one?",
            longLabels ? "Save and load the selected project" : "Save and load",
            longLabels ? "Load the selected project without saving" : "Load without saving", emphasizeCancel: danger)
        {
            DismissText = longLabels ? "Continue editing this project" : "Cancel",
            DefaultButton = choice,
        };

    private static void Scroll(Window dialog, bool bottom)
    {
        ScrollViewer scroll = dialog.FindControl<ScrollViewer>("MessageScroll")!;
        Assert.True(scroll.Extent.Height > scroll.Viewport.Height);
        scroll.Offset = bottom ? new Vector(0, scroll.Extent.Height) : default;
        if (bottom) Assert.True(scroll.Offset.Y > 0);
        else Assert.Equal(0, scroll.Offset.Y);
    }
}
