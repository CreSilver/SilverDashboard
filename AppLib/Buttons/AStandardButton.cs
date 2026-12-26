using System;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace AppLib.Buttons;

/// @brief Base class for standard text buttons with optional icons.
/// @details Tracks pointer and theme changes and delegates appearance to concrete button styles.
public abstract class AStandardButton : Button, IButton
{
    protected readonly TextBlock LabelBlock;

    private readonly StackPanel _contentPanel;
    private Control? _iconControl;
    private string _text = string.Empty;
    private string _icon = string.Empty;
    private bool _isActive;
    private IBrush? _accentBorderBrush;
    private bool _isHovered;
    private bool _isPressed;

    public string Text
    {
        get => _text;
        set
        {
            _text = value;
            LabelBlock.Text = value;
            LabelBlock.IsVisible = !string.IsNullOrEmpty(value);
        }
    }

    public string Icon
    {
        get => _icon;
        set => _icon = value;
    }

    public bool IsActive
    {
        get => _isActive;
        set
        {
            _isActive = value;
            ApplyVisualState();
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

    /// @brief Initializes the shared content, interaction tracking, and theme behavior.
    /// @param text Initial text displayed by the button.
    protected AStandardButton(string text = "")
    {
        LabelBlock = new TextBlock
        {
            Text = text,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
            FontSize = 13,
            FontWeight = FontWeight.Medium
        };

        _text = text;
        _contentPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Spacing = 6,
            Children = { LabelBlock }
        };
        Content = _contentPanel;
        BorderThickness = new Thickness(2);
        CornerRadius = new CornerRadius(4);
        Padding = new Thickness(12, 6);
        Cursor = new Cursor(StandardCursorType.Hand);
        HorizontalContentAlignment = HorizontalAlignment.Center;
        VerticalContentAlignment = VerticalAlignment.Center;

        // Avoid default Fluent hover flash by setting solid transitions
        Transitions = new Transitions
        {
            new BrushTransition { Property = BackgroundProperty, Duration = TimeSpan.FromMilliseconds(150) },
            new BrushTransition { Property = BorderBrushProperty, Duration = TimeSpan.FromMilliseconds(150) }
        };

        Classes.Add("sd-btn");
        PropertyChanged += (_, e) =>
        {
            if (e.Property == ForegroundProperty)
                ApplyIconTint();
            else if (e.Property == IsEnabledProperty)
            {
                Cursor = new Cursor(IsEnabled ? StandardCursorType.Hand : StandardCursorType.Arrow);
                ApplyVisualState();
            }
        };

        PointerEntered += (_, _) =>
        {
            _isHovered = true;
            ApplyVisualState();
        };
        PointerExited += (_, _) =>
        {
            _isHovered = false;
            _isPressed = false;
            ApplyVisualState();
        };
        PointerPressed += (_, _) =>
        {
            _isPressed = true;
            ApplyVisualState();
        };
        PointerReleased += (_, _) =>
        {
            _isPressed = false;
            ApplyVisualState();
        };
        ActualThemeVariantChanged += (_, _) => ApplyVisualState();
        AttachedToVisualTree += (_, _) => ApplyVisualState();
    }

    protected bool IsHovered => _isHovered;
    protected new bool IsPressed => _isPressed;

    /// @brief Replaces the displayed icon control and synchronizes its tint with the button.
    /// @param iconControl Icon control to display, or null to remove the icon.
    public void SetIconControl(Control? iconControl)
    {
        if (_iconControl != null)
            _contentPanel.Children.Remove(_iconControl);

        _iconControl = iconControl;
        if (_iconControl != null)
        {
            _iconControl.Width = 16;
            _iconControl.Height = 16;
            _iconControl.VerticalAlignment = VerticalAlignment.Center;
            _iconControl.HorizontalAlignment = HorizontalAlignment.Center;
            _contentPanel.Children.Insert(0, _iconControl);
        }

        LabelBlock.IsVisible = !string.IsNullOrEmpty(Text);
        ApplyIconTint();
    }

    /// @brief Applies the current foreground brush to an icon that supports tinting.
    private void ApplyIconTint()
    {
        if (_iconControl is IIconTintable tintable && Foreground is { } foreground)
            tintable.SetIconTint(foreground);
    }

    /// @brief Retrieves a color resource for the active theme, or returns its fallback.
    /// @param key Theme resource key.
    /// @param fallback Color used when the resource is unavailable or has another type.
    /// @return The resolved theme color or the supplied fallback.
    protected Color GetThemeColor(string key, Color fallback)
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

    /// @brief Adjusts each RGB channel by a clamped brightness delta.
    /// @param color Source color.
    /// @param delta Amount added to each RGB channel.
    /// @return Color with adjusted RGB channels and the original alpha.
    protected static Color ShiftBrightness(Color color, int delta)
    {
        byte Clamp(int v) => (byte)Math.Clamp(v, 0, 255);
        return Color.FromArgb(color.A, Clamp(color.R + delta), Clamp(color.G + delta), Clamp(color.B + delta));
    }

    /// @brief Applies the concrete button's appearance for the current state.
    protected abstract void ApplyVisualState();
}
