// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Nvt.Core.Avalonia.Inputs;
using Nvt.Core.Avalonia.Panels;
using Nvt.Core.Avalonia.Tests.Forms;
using Nvt.Core.Avalonia.Tests.ListMenu;
using Nvt.Core.Avalonia.Tests.Panels;
using Xunit;

namespace Nvt.Core.Avalonia.Tests.Theme;

public sealed class ContainerOutlineThicknessTests
{
    [AvaloniaFact]
    public void PanelFramesFollowWindowOverrides()
    {
        var panel = new CollapsiblePanel { Content = new TextBlock { Text = "Panel body" } };
        var shell = new WorkspaceShell();
        Window host = PanelsTestHost.Create(new StackPanel { Children = { panel, shell } });
        try
        {
            Border root = PanelsTestHost.Find<Border>(panel, "panelBlockRoot");
            Border content = PanelsTestHost.Find<Border>(panel, "panelBlockContent");
            Border[] boxes = [.. shell.GetVisualDescendants().OfType<Border>()
                .Where(border => border.Classes.Contains("workspaceTopLayerBox"))];
            Grid columns = Assert.Single(shell.GetVisualDescendants().OfType<Grid>(), grid => grid.ColumnSpacing == 12);
            Border body = Assert.IsType<Border>(columns.Parent);
            Border[] frames = [root, body, .. boxes];
            Assert.Equal(2, boxes.Length);
            Assert.All(frames, frame => Assert.Equal(new Thickness(1), frame.BorderThickness));
            Assert.Equal(new Thickness(0, 1, 0, 0), content.BorderThickness);

            host.Resources["Nvt.Panel.BorderThickness"] = new Thickness(3, 4, 5, 6);
            host.Resources["Nvt.Panel.DividerThickness"] = new Thickness(0, 7, 0, 0);
            host.UpdateLayout();

            Assert.All(frames, frame => Assert.Equal(new Thickness(3, 4, 5, 6), frame.BorderThickness));
            Assert.Equal(new Thickness(0, 7, 0, 0), content.BorderThickness);
        }
        finally { host.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ScrubberFramesFollowWindowOverridesExceptTheInlineVariant(bool inline)
    {
        var scrubber = new NumberScrubber();
        if (inline) scrubber.Classes.Add("inlineInput");
        Window host = InlineScrubberTestHost.Create(scrubber, inline: inline);
        try
        {
            ListMenuTestHost.Show(host);
            Border body = InlineScrubberTestHost.Body(scrubber);
            Border spin = Assert.Single(scrubber.GetVisualDescendants().OfType<Border>(),
                part => part.Name == "ScrubArea");
            Thickness frameBefore = body.BorderThickness;
            Thickness spinBefore = spin.BorderThickness;

            host.Resources["Nvt.NumberScrubber.BorderThickness"] = new Thickness(3);
            host.Resources["Nvt.NumberScrubber.SpinBorderThickness"] = new Thickness(4, 0, 0, 0);
            ListMenuTestHost.Flush(host);

            Assert.Equal(inline ? frameBefore : new Thickness(3), body.BorderThickness);
            Assert.Equal(inline ? spinBefore : new Thickness(4, 0, 0, 0), spin.BorderThickness);
        }
        finally { host.Close(); }
    }
}
