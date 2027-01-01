// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using CommunityToolkit.Mvvm.Input;
using Nvt.Core.Avalonia.LogConsole;
using Xunit;

namespace Nvt.Core.Avalonia.Tests.LogConsole;

/// <summary>Verifies that each export item of the More menu does its own action.</summary>
public sealed class ConsoleHeaderExportTests
{
    /// <summary>Each export item runs the host command that matches its label, and no other.</summary>
    [AvaloniaTheory]
    [InlineData("Copy selected", "copy selected")]
    [InlineData("Copy visible rows", "copy visible")]
    [InlineData("Save as .log", "save log")]
    public void ExportItemRunsItsOwnHostCommand(string label, string action)
    {
        using var fixture = new ConsoleTestStore();
        using var controller = fixture.Controller();
        var actions = new List<string>();
        var header = new ConsoleHeader
        {
            Controller = controller,
            CopySelectedCommand = new RelayCommand(() => actions.Add("copy selected")),
            CopyVisibleCommand = new RelayCommand(() => actions.Add("copy visible")),
            SaveLogCommand = new RelayCommand(() => actions.Add("save log"))
        };
        var window = ConsoleTestView.Create(header, height: 400);
        try
        {
            ClickMoreItem(header, window, label);

            Assert.Equal([action], actions);
        }
        finally { window.Close(); }
    }

    /// <summary>Each inclusion switch changes only the option that its label names.</summary>
    [AvaloniaTheory]
    [InlineData("Include time", false, true)]
    [InlineData("Include level", true, false)]
    public void InclusionSwitchChangesOnlyItsOwnOption(string label, bool includeTime, bool includeLevel)
    {
        using var fixture = new ConsoleTestStore();
        using var controller = fixture.Controller();
        var header = new ConsoleHeader { Controller = controller };
        var window = ConsoleTestView.Create(header, height: 400);
        try
        {
            ClickMoreItem(header, window, label);

            Assert.Equal(includeTime, controller.ExportOptions.IncludeTime);
            Assert.Equal(includeLevel, controller.ExportOptions.IncludeLevel);
        }
        finally { window.Close(); }
    }

    private static void ClickMoreItem(ConsoleHeader header, Window window, string label)
    {
        var button = header.FindControl<Button>("More")!;
        var menu = Assert.IsType<MenuFlyout>(button.Flyout);
        menu.ShowAt(button);
        ConsoleTestView.Pump(window);
        ConsoleTestView.ClickMenu(window, menu.Items.OfType<MenuItem>().Single(item => Equals(item.Header, label)));
    }
}
