using System;
using System.Collections.Generic;
using AppLib.Buttons;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace AppLib.Switches;

/// @brief Cohesive icon-based segmented switch styled with application theme resources.
public class ImageSwich : Border, ISwich
{
    private sealed class SegmentEntry
    {
        public required string Value { get; init; }
        public required Control Icon { get; init; }
        public required Border Container { get; init; }
        public bool IsHovered { get; set; }
    }

    private readonly List<SegmentEntry> _segments = new();
    private readonly StackPanel _panel;
    private int _selectedIndex = -1;
    private IBrush? _accentBorderBrush;

    public int ItemCount => _segments.Count;

    public int SelectedIndex
    {
        get => _selectedIndex;
        set
        {
            if (_segments.Count == 0)
            {
                _selectedIndex = -1;
                return;
            }

            var clamped = Math.Clamp(value, 0, _segments.Count - 1);
            if (_selectedIndex == clamped)
                return;

            _selectedIndex = clamped;
            ApplyVisualState();
            SelectedIndexChanged?.Invoke(this, _selectedIndex);
        }
    }

    public string? SelectedValue =>
        _selectedIndex >= 0 && _selectedIndex < _segments.Count
            ? _segments[_selectedIndex].Value
            : null;

    public IBrush? AccentBorderBrush
    {
        get => _accentBorderBrush;
        set
        {
            _accentBorderBrush = value;
            ApplyVisualState();
        }
    }

    public event EventHandler<int>? SelectedIndexChanged;

    /// @brief Initializes a segmented icon switch with default application styling.
    public ImageSwich()
    {
        _panel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 2,
            VerticalAlignment = VerticalAlignment.Center
        };

        BorderThickness = new Thickness(2);
        CornerRadius = new CornerRadius(6);
        Padding = new Thickness(3);
        Child = _panel;

        ActualThemeVariantChanged += (_, _) => ApplyVisualState();
        AttachedToVisualTree += (_, _) => ApplyVisualState();
        ApplyVisualState();
    }

    /// @brief Appends a selectable icon segment to the switch.
    /// @param value Value associated with the segment.
    /// @param icon Icon control rendered inside the segment.
    /// @param tooltip Optional tooltip text shown on hover.
    /// @return The current switch instance for fluent configuration.
    public ImageSwich AddOption(string value, Control icon, string? tooltip = null)
    {
        icon.HorizontalAlignment = HorizontalAlignment.Center;
        icon.VerticalAlignment = VerticalAlignment.Center;

        var container = new Border
        {
            CornerRadius = new CornerRadius(4),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(12, 6),
            MinWidth = 42,
            Cursor = new Cursor(StandardCursorType.Hand),
            Child = icon,
            Transitions = new Transitions
            {
                new BrushTransition { Property = BackgroundProperty, Duration = TimeSpan.FromMilliseconds(120) },
                new BrushTransition { Property = BorderBrushProperty, Duration = TimeSpan.FromMilliseconds(120) }
            }
        };

        if (!string.IsNullOrEmpty(tooltip))
            ToolTip.SetTip(container, tooltip);

        var entry = new SegmentEntry
        {
            Value = value,
            Icon = icon,
            Container = container
        };

        var index = _segments.Count;
        container.PointerEntered += (_, _) =>
        {
            entry.IsHovered = true;
            ApplyVisualState();
        };
        container.PointerExited += (_, _) =>
        {
            entry.IsHovered = false;
            ApplyVisualState();
        };
        container.PointerPressed += (_, _) => SelectedIndex = index;

        _segments.Add(entry);
        _panel.Children.Add(container);

        if (_selectedIndex == -1)
            _selectedIndex = 0;

        ApplyVisualState();
        return this;
    }

    /// @brief Selects the segment matching the supplied value.
    /// @param value Value to select.
    /// @param comparison String comparison rule.
    /// @return True if a matching segment was found; otherwise, false.
    public bool SelectByValue(string value, StringComparison comparison = StringComparison.OrdinalIgnoreCase)
    {
        for (var i = 0; i < _segments.Count; i++)
        {
            if (string.Equals(_segments[i].Value, value, comparison))
            {
                SelectedIndex = i;
                return true;
            }
        }

        return false;
    }

    /// @brief Updates container, segment, and icon colors for the current theme and selection state.
    private void ApplyVisualState()
    {
        var surface = GetThemeColor("BgSurfaceBrush", Color.Parse("#181818"));
        var elevated = GetThemeColor("BgElevatedBrush", Color.Parse("#282828"));
        var divider = GetThemeColor("BorderDividerBrush", Color.Parse("#282828"));
        var textPrimary = GetThemeColor("TextPrimaryBrush", Color.Parse("#FCFCFC"));
        var textSecondary = GetThemeColor("TextSecondaryBrush", Color.Parse("#8A8A8A"));
        var hoverTint = GetThemeColor("ButtonHoverTintBrush", Color.FromArgb(20, 252, 252, 252));
        var accent = GetThemeColor("AccentBrush", Color.Parse("#2563EB"));

        Background = new SolidColorBrush(surface);
        BorderBrush = new SolidColorBrush(divider);

        var primaryBrush = new SolidColorBrush(textPrimary);
        var secondaryBrush = new SolidColorBrush(textSecondary);

        for (var i = 0; i < _segments.Count; i++)
        {
            var segment = _segments[i];
            var isSelected = i == _selectedIndex;

            if (isSelected)
            {
                segment.Container.Background = new SolidColorBrush(elevated);
                segment.Container.BorderBrush = _accentBorderBrush ?? new SolidColorBrush(accent);
                if (segment.Icon is IIconTintable tintable)
                    tintable.SetIconTint(primaryBrush);
            }
            else
            {
                segment.Container.Background = segment.IsHovered
                    ? new SolidColorBrush(hoverTint)
                    : Brushes.Transparent;
                segment.Container.BorderBrush = Brushes.Transparent;
                if (segment.Icon is IIconTintable tintable)
                    tintable.SetIconTint(segment.IsHovered ? primaryBrush : secondaryBrush);
            }
        }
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
