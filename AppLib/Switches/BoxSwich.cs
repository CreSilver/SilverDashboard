using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace AppLib.Switches;

/// @brief Tabbed box switch control combining a header strip with a themed content surface.
public class BoxSwich : StackPanel, ISwich
{
    private sealed class TabEntry
    {
        public required string Title { get; init; }
        public required Control Content { get; init; }
        public required Border Header { get; init; }
        public required TextBlock Label { get; init; }
        public bool IsHovered { get; set; }
    }

    private readonly List<TabEntry> _tabs = new();
    private readonly StackPanel _headerStrip;
    private readonly Border _contentHost;
    private int _selectedIndex = -1;
    private IBrush? _accentBorderBrush;

    public int ItemCount => _tabs.Count;

    public int SelectedIndex
    {
        get => _selectedIndex;
        set
        {
            if (_tabs.Count == 0)
            {
                _selectedIndex = -1;
                return;
            }

            var clamped = Math.Clamp(value, 0, _tabs.Count - 1);
            if (_selectedIndex == clamped)
                return;

            _selectedIndex = clamped;
            ApplyVisualState();
            SelectedIndexChanged?.Invoke(this, _selectedIndex);
        }
    }

    public IBrush? AccentBorderBrush
    {
        get => _accentBorderBrush;
        set
        {
            _accentBorderBrush = value;
            ApplyVisualState();
        }
    }

    public Thickness ContentPadding
    {
        get => _contentHost.Padding;
        set => _contentHost.Padding = value;
    }

    public event EventHandler<int>? SelectedIndexChanged;

    /// @brief Initializes a tabbed box switch with default application styling.
    public BoxSwich()
    {
        Spacing = 0;

        _headerStrip = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 4,
            Margin = new Thickness(0, 0, 0, -2),
            ZIndex = 1
        };

        _contentHost = new Border
        {
            BorderThickness = new Thickness(2),
            CornerRadius = new CornerRadius(0, 8, 8, 8),
            Padding = new Thickness(14)
        };

        Children.Add(_headerStrip);
        Children.Add(_contentHost);

        ActualThemeVariantChanged += (_, _) => ApplyVisualState();
        AttachedToVisualTree += (_, _) => ApplyVisualState();
        ApplyVisualState();
    }

    /// @brief Appends a tab header and its associated content control.
    /// @param title Label displayed in the tab header.
    /// @param content Control shown inside the box when the tab is active.
    /// @return The current switch instance for fluent configuration.
    public BoxSwich AddTab(string title, Control content)
    {
        var label = new TextBlock
        {
            Text = title,
            FontSize = 14,
            FontWeight = FontWeight.SemiBold,
            VerticalAlignment = VerticalAlignment.Center
        };

        var header = new Border
        {
            CornerRadius = new CornerRadius(8, 8, 0, 0),
            BorderThickness = new Thickness(2, 2, 2, 0),
            Padding = new Thickness(14, 8),
            Cursor = new Cursor(StandardCursorType.Hand),
            Child = label,
            Transitions = new Transitions
            {
                new BrushTransition { Property = BackgroundProperty, Duration = TimeSpan.FromMilliseconds(120) },
                new BrushTransition { Property = Border.BorderBrushProperty, Duration = TimeSpan.FromMilliseconds(120) }
            }
        };

        var entry = new TabEntry
        {
            Title = title,
            Content = content,
            Header = header,
            Label = label
        };

        var index = _tabs.Count;
        header.PointerEntered += (_, _) =>
        {
            entry.IsHovered = true;
            ApplyVisualState();
        };
        header.PointerExited += (_, _) =>
        {
            entry.IsHovered = false;
            ApplyVisualState();
        };
        header.PointerPressed += (_, _) => SelectedIndex = index;

        _tabs.Add(entry);
        _headerStrip.Children.Add(header);

        if (_selectedIndex == -1)
            _selectedIndex = 0;

        ApplyVisualState();
        return this;
    }

    /// @brief Updates header tabs, content host borders, and active tab content for the current theme.
    private void ApplyVisualState()
    {
        var elevated = GetThemeColor("BgElevatedBrush", Color.Parse("#282828"));
        var surface = GetThemeColor("BgSurfaceBrush", Color.Parse("#181818"));
        var borderSubtle = GetThemeColor("BorderSubtleBrush", Color.FromArgb(20, 252, 252, 252));
        var textPrimary = GetThemeColor("TextPrimaryBrush", Color.Parse("#FCFCFC"));
        var textSecondary = GetThemeColor("TextSecondaryBrush", Color.Parse("#8A8A8A"));
        var hoverTint = GetThemeColor("ButtonHoverTintBrush", Color.FromArgb(20, 252, 252, 252));

        var borderBrush = _accentBorderBrush ?? new SolidColorBrush(borderSubtle);
        _contentHost.Background = new SolidColorBrush(elevated);
        _contentHost.BorderBrush = borderBrush;

        var primaryBrush = new SolidColorBrush(textPrimary);
        var secondaryBrush = new SolidColorBrush(textSecondary);

        for (var i = 0; i < _tabs.Count; i++)
        {
            var tab = _tabs[i];
            var isSelected = i == _selectedIndex;

            if (isSelected)
            {
                tab.Header.Background = new SolidColorBrush(elevated);
                tab.Header.BorderBrush = borderBrush;
                tab.Header.BorderThickness = new Thickness(2, 2, 2, 0);
                tab.Header.Margin = new Thickness(0, 0, 0, 0);
                tab.Header.ZIndex = 2;
                tab.Label.Foreground = primaryBrush;
                _contentHost.Child = tab.Content;
            }
            else
            {
                tab.Header.Background = tab.IsHovered
                    ? new SolidColorBrush(hoverTint)
                    : new SolidColorBrush(surface);
                tab.Header.BorderBrush = new SolidColorBrush(borderSubtle);
                tab.Header.BorderThickness = new Thickness(2, 2, 2, 2);
                tab.Header.Margin = new Thickness(0, 3, 0, 0);
                tab.Header.ZIndex = 0;
                tab.Label.Foreground = tab.IsHovered ? primaryBrush : secondaryBrush;
            }
        }

        if (_tabs.Count == 0)
            _contentHost.Child = null;
    }

    /// @brief Retrieves a color resource for the active theme, or returns its fallback.
    private Color GetThemeColor(string key, Color fallback)
    {
        if (Application.Current != null &&
            Application.Current.TryGetResource(key, ActualThemeVariant, out var resource))
        {
            if (resource is SolidColorBrush brush)
                return brush.Color;
            if (resource is Color color)
                return color;
        }

        return fallback;
    }
}
