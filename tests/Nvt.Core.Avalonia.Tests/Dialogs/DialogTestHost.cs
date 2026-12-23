// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Themes.Fluent;

namespace Nvt.Core.Avalonia.Tests.Dialogs;

/// <summary>Builds a dialog under the Fluent templates and the Core button roles that an application loads.</summary>
internal sealed class DialogTestHost<TDialog> : IDisposable
    where TDialog : Window
{
    private readonly FluentTheme _fluent = new();
    private readonly TDialog _dialog;

    internal DialogTestHost(Func<TDialog> create)
    {
        // A window styles its content while it loads, so the theme comes first.
        Application.Current!.Styles.Add(_fluent);
        _dialog = create();
        var buttons = new Uri("avares://Nvt.Core.Avalonia/Theme/ButtonStyles.axaml");
        _dialog.Styles.Add(new StyleInclude(buttons) { Source = buttons });
        _dialog.Classes.Add("reducedMotion");
    }

    internal TDialog Dialog => _dialog;

    internal void RunJobs() => UiTestDispatcher.Capture(_dialog).RunJobs();

    internal Rect BoundsOf(string name)
    {
        Control control = _dialog.FindControl<Control>(name)!;
        return new(control.TranslatePoint(default, _dialog)!.Value, control.Bounds.Size);
    }

    public void Dispose()
    {
        _dialog.Close();
        Application.Current!.Styles.Remove(_fluent);
    }
}
