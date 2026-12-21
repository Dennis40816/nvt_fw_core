// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Nvt.Core.Avalonia.Tests.ListMenu;
using Xunit;

namespace Nvt.Core.Avalonia.Tests.Theme;

public sealed class OutlineThicknessTests
{
    [AvaloniaTheory]
    [InlineData("Nvt.Button.BorderThickness", "actionNeutral", "RoleBorder", false, false)]
    [InlineData("Nvt.Button.BorderThickness", "actionNeutral", "RoleBorder", true, false)]
    // Only a selected primary button draws the pressed frame, so this token has no unchecked case.
    [InlineData("Nvt.Button.PrimaryPressedBorderThickness", "actionPrimary", "PrimaryPressedBorder", true, false)]
    [InlineData("Nvt.Button.MarkedBorderThickness", "actionGhost flat marked", "RoleBorder", false, false)]
    [InlineData("Nvt.Button.MarkedBorderThickness", "actionGhost flat marked", "RoleBorder", true, false)]
    [InlineData("Nvt.ChipStatus.BorderThickness", "chipStatus", null, false, false)]
    [InlineData("Nvt.Toggle.SoftCheckedBorderThickness", "toggleSoft", "ToggleCheckedOutline", true, false)]
    [InlineData("Nvt.Toggle.SoftCheckedPointerOverBorderThickness", "toggleSoft", "ToggleCheckedOutline", true, true)]
    public void WindowOverridesApplyBeforeAndAfterShowing(string key, string role, string? partName,
        bool toggle, bool pointerOver)
    {
        Control control = role == "chipStatus" ? new Border()
            : toggle ? new ToggleButton { IsChecked = true } : new Button();
        control.Classes.AddRange(role.Split(' '));
        var pseudo = (IPseudoClasses)control.Classes;
        Window host = SharedRoleHost.Create(control, dark: false, square: false, none: false);
        try
        {
            host.Resources[key] = new Thickness(3, 4, 5, 6);
            ListMenuTestHost.Show(host);
            pseudo.Set(":pressed", true);
            pseudo.Set(":pointerover", pointerOver);
            ListMenuTestHost.Flush(host);
            Border outline = control as Border ?? Assert.Single(control.GetVisualDescendants().OfType<Border>(),
                part => part.Name == partName);
            Assert.True(outline.IsVisible);
            Assert.Equal(new Thickness(3, 4, 5, 6), outline.BorderThickness);

            host.Resources[key] = new Thickness(6, 5, 4, 3);
            ListMenuTestHost.Flush(host);

            Assert.Equal(new Thickness(6, 5, 4, 3), outline.BorderThickness);
        }
        finally { host.Close(); }
    }

    [AvaloniaFact]
    public void CheckedPointerOverOutlineKeepsPriorityAcrossLiveUpdatesAndStateChanges()
    {
        var toggle = new ToggleButton { Classes = { "toggleSoft" }, IsChecked = true };
        Window host = SharedRoleHost.Create(toggle, dark: false, square: false, none: false);
        try
        {
            host.Resources["Nvt.Toggle.SoftCheckedBorderThickness"] = new Thickness(3);
            host.Resources["Nvt.Toggle.SoftCheckedPointerOverBorderThickness"] = new Thickness(5);
            ListMenuTestHost.Show(host);
            Border outline = Assert.Single(toggle.GetVisualDescendants().OfType<Border>(),
                part => part.Name == "ToggleCheckedOutline");
            Assert.Equal(new Thickness(3), outline.BorderThickness);

            var pseudo = (IPseudoClasses)toggle.Classes;
            pseudo.Set(":pointerover", true);
            ListMenuTestHost.Flush(host);
            Assert.Equal(new Thickness(5), outline.BorderThickness);

            host.Resources["Nvt.Toggle.SoftCheckedBorderThickness"] = new Thickness(7);
            ListMenuTestHost.Flush(host);
            Assert.Equal(new Thickness(5), outline.BorderThickness);
            host.Resources["Nvt.Toggle.SoftCheckedPointerOverBorderThickness"] = new Thickness(9);
            ListMenuTestHost.Flush(host);
            Assert.Equal(new Thickness(9), outline.BorderThickness);

            pseudo.Set(":pointerover", false);
            ListMenuTestHost.Flush(host);
            Assert.Equal(new Thickness(7), outline.BorderThickness);
            pseudo.Set(":pointerover", true);
            toggle.IsEnabled = false;
            ListMenuTestHost.Flush(host);
            Assert.False(outline.IsVisible);
            Assert.Equal(new Thickness(7), outline.BorderThickness);
            toggle.IsEnabled = true;
            ListMenuTestHost.Flush(host);
            Assert.True(outline.IsVisible);
            Assert.Equal(new Thickness(9), outline.BorderThickness);
        }
        finally { host.Close(); }
    }
}
