// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Xunit;
using static Nvt.Core.Avalonia.Tests.ListMenu.ListMenuTestHost;

namespace Nvt.Core.Avalonia.Tests.Theme;

internal sealed class PopupSurfaceTestHost : IDisposable
{
    private readonly IResourceDictionary _originalResources;
    private readonly ThemeVariant? _originalVariant;
    private readonly Style _overlayStyle = new(selector => selector.OfType<Popup>())
    {
        Setters = { new Setter(Popup.ShouldUseOverlayLayerProperty, true) },
    };
    private readonly string _kind;
    private readonly Button _target = new() { Content = "Open sample popup" };
    private readonly MenuItem _menuItem = new() { Header = "Open sample document" };
    private readonly TextBlock _flyoutText = new() { Text = "Panel settings", FontSize = 16 };
    private PopupFlyoutBase? _flyout;
    private ContextMenu? _contextMenu;

    internal PopupSurfaceTestHost(bool dark, bool coreTokens, bool listStyles, bool aliases = true, string kind = "combobox")
    {
        _kind = kind;
        Application app = Application.Current!;
        app.Styles.Add(_overlayStyle);
        _originalResources = app.Resources;
        _originalVariant = app.RequestedThemeVariant;
        app.Resources = new ResourceDictionary();
        app.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
        if (coreTokens) AddResources(app.Resources, "ThemeTokens");
        else
        {
            app.Resources.ThemeDictionaries[ThemeVariant.Light] = new ResourceDictionary
            {
                ["NfcSurfaceBrush"] = new SolidColorBrush(Color.Parse("#E6F4EA")),
                ["NfcBorderBrush"] = new SolidColorBrush(Color.Parse("#246B45")),
            };
            app.Resources.ThemeDictionaries[ThemeVariant.Dark] = new ResourceDictionary
            {
                ["NfcSurfaceBrush"] = new SolidColorBrush(Color.Parse("#162D25")),
                ["NfcBorderBrush"] = new SolidColorBrush(Color.Parse("#8BCFA3")),
            };
        }
        if (aliases) AddResources(app.Resources, "PopupSurfaceTokens");
        Combo = new ComboBox
        {
            Width = 280,
            HorizontalAlignment = HorizontalAlignment.Left,
            ItemsSource = new[] { "Option alpha", "Option beta (selected)", "Option gamma (hovered)", "Option delta" },
            SelectedIndex = 1,
        };
        Window = Create(new StackPanel
        {
            Margin = new Thickness(48),
            Spacing = 20,
            Children = { new TextBlock { Text = $"Application surface / {kind}", FontSize = 20 },
                kind == "combobox" ? Combo : _target },
        }, dark, core: false, width: 560, height: 360);
        // Keep Fluent at application scope so the application resources override its defaults.
        Window.Styles.Clear();
        Window.ClearValue(Window.RequestedThemeVariantProperty);
        if (listStyles) Include(Window, "ListStyles");
        Window.Bind(TemplatedControl.BackgroundProperty, new DynamicResourceExtension("NfcSurfaceBrush"));
        if (coreTokens) Window.Bind(TemplatedControl.ForegroundProperty, new DynamicResourceExtension("NfcTextBrush"));
    }

    internal Window Window { get; }
    internal ComboBox Combo { get; }

    internal Border Open()
    {
        Show(Window);
        if (_kind == "combobox")
        {
            Popup popup = Assert.Single(Combo.GetVisualDescendants().OfType<Popup>());
            popup.ShouldUseOverlayLayer = true;
            Combo.IsDropDownOpen = true;
            Flush(Window);
            Assert.True(popup.IsOpen);
            return Assert.Single(popup.Child!.GetVisualDescendants().Prepend(popup.Child).OfType<Border>(),
                border => border.Name == "PopupBorder");
        }
        Control presenter;
        if (_kind == "contextmenu")
        {
            _contextMenu = new ContextMenu { Items = { _menuItem, new MenuItem { Header = "View details" } } };
            _target.ContextMenu = _contextMenu;
            _contextMenu.Open(_target);
            Flush(Window);
            Assert.True(_contextMenu.IsOpen);
            presenter = _contextMenu;
        }
        else
        {
            _flyout = _kind == "menuflyout"
                ? new MenuFlyout { Items = { _menuItem, new MenuItem { Header = "View details" } } }
                : new Flyout
                {
                    Content = new StackPanel
                    {
                        Spacing = 12,
                        Children = { _flyoutText, new TextBlock { Text = "Synthetic English content for surface review." } },
                    }
                };
            _target.Flyout = _flyout;
            _flyout.ShowAt(_target);
            Flush(Window);
            Assert.True(_flyout.IsOpen);
            presenter = _kind == "menuflyout"
                ? Assert.Single(_menuItem.GetVisualAncestors().OfType<MenuFlyoutPresenter>())
                : Assert.Single(_flyoutText.GetVisualAncestors().OfType<FlyoutPresenter>());
        }
        return Assert.Single(presenter.GetVisualDescendants().OfType<Border>(),
            border => border.TemplatedParent == presenter && border.BorderThickness.Top > 0);
    }

    internal bool IsOpen => _kind == "combobox" ? Combo.IsDropDownOpen
        : _contextMenu?.IsOpen ?? _flyout?.IsOpen ?? false;

    /// <summary>A forms window that also carries the opt-in popup surface dictionary, for the contrast tables.</summary>
    internal static Window CreateContrastWindow(bool dark)
    {
        Window host = Forms.FormsTestHost.Create(new TextBlock { Text = "Contrast" }, dark);
        AddResources(host.Resources, "PopupSurfaceTokens");
        return host;
    }

    private static void AddResources(IResourceDictionary resources, string name)
    {
        var uri = new Uri($"avares://Nvt.Core.Avalonia/Theme/{name}.axaml");
        resources.MergedDictionaries.Add(new ResourceInclude(uri) { Source = uri });
    }

    public void Dispose()
    {
        _flyout?.Hide();
        _contextMenu?.Close();
        Combo.IsDropDownOpen = false;
        Window.Close();
        Application.Current!.Styles.Remove(_overlayStyle);
        Application.Current.Resources = _originalResources;
        Application.Current.RequestedThemeVariant = _originalVariant;
    }
}
