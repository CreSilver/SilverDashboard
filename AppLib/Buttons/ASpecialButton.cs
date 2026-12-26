using System;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace AppLib.Buttons;

/// @brief Selects the layout density used by sidebar buttons.
public enum SidebarButtonDensity
{
    Classic,
    Compact
}

/// @brief Base class for sidebar buttons with active, hover, and accent states.
/// @details Concrete buttons provide their own content layout while this class manages shared interaction styling.
public abstract class ASpecialButton : Button, IButton
{
    private string _text = string.Empty;
    private string _icon = string.Empty;
    private bool _isActive;
    private IBrush? _accentBorderBrush;
    private bool _alwaysShowAccentBorder;
    private SidebarButtonDensity _density = SidebarButtonDensity.Classic;
    private bool _isHovered;
    private bool _isPressed;

    public string Text
    {
        get => _text;
        set
        {
            _text = value;
            UpdateContent();
        }
    }

    public string Icon
    {
        get => _icon;
        set
        {
            _icon = value;
            UpdateContent();
        }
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

    public bool AlwaysShowAccentBorder
    {
        get => _alwaysShowAccentBorder;
        set
        {
            _alwaysShowAccentBorder = value;
            ApplyVisualState();
        }
    }

    public SidebarButtonDensity Density
    {
        get => _density;
        set
        {
            _density = value;
            ApplyDensity();
        }
    }

    protected bool IsHovered => _isHovered;
    protected new bool IsPressed => _isPressed;

    /// @brief Initializes the shared icon, label, pointer tracking, and visual transitions.
    /// @param icon Initial icon identifier.
    /// @param text Initial label.
    protected ASpecialButton(string icon = "", string text = "")
    {
        _icon = icon;
        _text = text;

        BorderThickness = new Thickness(2);
        CornerRadius = new CornerRadius(4);
        Cursor = new Cursor(StandardCursorType.Hand);
        VerticalContentAlignment = VerticalAlignment.Center;

        Transitions = new Transitions
        {
            new BrushTransition { Property = BackgroundProperty, Duration = TimeSpan.FromMilliseconds(150) },
            new BrushTransition { Property = BorderBrushProperty, Duration = TimeSpan.FromMilliseconds(150) }
        };

        Classes.Add("sd-btn");
        PropertyChanged += (_, e) =>
        {
            if (e.Property == IsEnabledProperty)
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

    /// @brief Synchronizes the visual content with the button's current properties.
    protected abstract void UpdateContent();

    /// @brief Applies dimensions and spacing for the selected density.
    protected abstract void ApplyDensity();

    /// @brief Updates background, border, and foreground brushes for the current interaction state.
    protected virtual void ApplyVisualState()
    {
        var transparent = GetThemeColor("ButtonTransparentBrush", Color.FromArgb(0, 252, 252, 252));
        var hover = GetThemeColor("ButtonHoverTintBrush", Color.FromArgb(20, 252, 252, 252));
        var pressed = GetThemeColor("ButtonPressedTintBrush", Color.FromArgb(36, 252, 252, 252));
        var active = GetThemeColor("ButtonActiveTintBrush", Color.FromArgb(30, 252, 252, 252));
        var highlight = GetThemeColor("BorderHighlightBrush", Color.FromArgb(40, 252, 252, 252));
        var textPrimary = GetThemeColor("TextPrimaryBrush", Color.Parse("#FCFCFC"));
        var textSecondary = GetThemeColor("TextSecondaryBrush", Color.Parse("#8A8A8A"));

        if (!IsEnabled)
        {
            Background = new SolidColorBrush(Color.FromArgb(
                30,
                textSecondary.R,
                textSecondary.G,
                textSecondary.B));
            BorderBrush = new SolidColorBrush(Color.FromArgb(
                100,
                textSecondary.R,
                textSecondary.G,
                textSecondary.B));
            Foreground = new SolidColorBrush(Color.FromArgb(
                128,
                textSecondary.R,
                textSecondary.G,
                textSecondary.B));
            ApplyForeground(Foreground);
            return;
        }

        if (IsPressed)
        {
            Background = new SolidColorBrush(pressed);
        }
        else if (IsActive)
        {
            Background = new SolidColorBrush(active);
        }
        else if (IsHovered)
        {
            Background = new SolidColorBrush(hover);
        }
        else
        {
            Background = new SolidColorBrush(transparent);
        }

        if (IsActive)
        {
            BorderBrush = AccentBorderBrush ?? new SolidColorBrush(highlight);
        }
        else if (AlwaysShowAccentBorder && AccentBorderBrush != null)
        {
            BorderBrush = AccentBorderBrush;
        }
        else
        {
            BorderBrush = new SolidColorBrush(transparent);
        }

        var fgColor = (IsActive || IsHovered) ? textPrimary : textSecondary;
        Foreground = new SolidColorBrush(fgColor);
        ApplyForeground(Foreground);
    }

    /// @brief Applies a foreground brush to all content owned by the concrete button.
    /// @param brush Brush to apply.
    protected abstract void ApplyForeground(IBrush brush);
}
