using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace AppLib.Buttons;

/// @brief Sidebar button that displays an icon beside a text label.
/// @details Supports compact sizing and an icon-only compact mode with a label tooltip.
public class IconTextButton : ASpecialButton
{
    private readonly StackPanel _panel;
    private readonly TextBlock _iconBlock;
    private readonly TextBlock _textBlock;
    private Control? _iconControl;
    private bool _isCompactMode;

    public bool IsCompactMode
    {
        get => _isCompactMode;
        set
        {
            _isCompactMode = value;
            ApplyCompactMode();
        }
    }

    /// @brief Creates an icon-and-text button.
    /// @param icon Initial icon identifier.
    /// @param text Initial label.
    public IconTextButton(string icon = "", string text = "") : base(icon, text)
    {
        _iconBlock = new TextBlock
        {
            Text = icon,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
            TextAlignment = TextAlignment.Center,
            Width = 20
        };

        _textBlock = new TextBlock
        {
            Text = text,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis
        };

        _panel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center,
            Spacing = 8,
            Children = { _iconBlock, _textBlock }
        };

        Content = _panel;
        HorizontalAlignment = HorizontalAlignment.Stretch;
        HorizontalContentAlignment = HorizontalAlignment.Left;

        ApplyDensity();
        ApplyCompactMode();
        ApplyVisualState();
    }

    /// @brief Refreshes the icon, label, and compact-mode tooltip.
    protected override void UpdateContent()
    {
        _iconBlock.Text = Icon;
        _textBlock.Text = Text;
        ToolTip.SetTip(this, _isCompactMode && !string.IsNullOrEmpty(Text) ? Text : null);
    }

    /// @brief Replaces the text icon with a custom control, if supplied.
    /// @param iconControl Custom icon control, or null to restore the text icon.
    public void SetIconControl(Control? iconControl)
    {
        if (_iconControl != null)
            _panel.Children.Remove(_iconControl);

        _iconControl = iconControl;
        if (_iconControl == null)
        {
            _iconBlock.IsVisible = true;
            return;
        }

        _iconBlock.IsVisible = false;
        _iconControl.VerticalAlignment = VerticalAlignment.Center;
        _iconControl.HorizontalAlignment = HorizontalAlignment.Center;
        _panel.Children.Insert(0, _iconControl);
        ApplyDensity();
        if (Foreground is { } foreground)
            ApplyForeground(foreground);
    }

    /// @brief Applies the dimensions and spacing associated with the selected density.
    protected override void ApplyDensity()
    {
        if (Density == SidebarButtonDensity.Compact)
        {
            Height = 28;
            Padding = new Thickness(6, 4);
            _panel.Spacing = 6;
            _iconBlock.FontSize = 14;
            _iconBlock.Width = 16;
            _textBlock.FontSize = 12;
            if (_iconControl != null)
            {
                _iconControl.Width = 16;
                _iconControl.Height = 16;
            }
        }
        else
        {
            Height = 36;
            Padding = new Thickness(10, 6);
            _panel.Spacing = 8;
            _iconBlock.FontSize = 18;
            _iconBlock.Width = 20;
            _textBlock.FontSize = 14;
            if (_iconControl != null)
            {
                _iconControl.Width = 20;
                _iconControl.Height = 20;
            }
        }

        if (_isCompactMode)
        {
            ApplyCompactMode();
        }
    }

    /// @brief Switches between the full label layout and fixed-width icon-only layout.
    private void ApplyCompactMode()
    {
        if (_isCompactMode)
        {
            _textBlock.IsVisible = false;
            var size = Density == SidebarButtonDensity.Compact ? 28 : 36;
            Width = size;
            Padding = new Thickness(Density == SidebarButtonDensity.Compact ? 4 : 6);
            HorizontalAlignment = HorizontalAlignment.Center;
            HorizontalContentAlignment = HorizontalAlignment.Center;
            ToolTip.SetTip(this, string.IsNullOrEmpty(Text) ? null : Text);
        }
        else
        {
            _textBlock.IsVisible = true;
            Width = double.NaN;
            Padding = Density == SidebarButtonDensity.Compact
                ? new Thickness(6, 4)
                : new Thickness(10, 6);
            HorizontalAlignment = HorizontalAlignment.Stretch;
            HorizontalContentAlignment = HorizontalAlignment.Left;
            ToolTip.SetTip(this, null);
        }
    }

    /// @brief Applies the foreground brush to the label and any tintable icon.
    /// @param brush Brush to apply.
    protected override void ApplyForeground(IBrush brush)
    {
        var primaryColor = GetThemeColor(
            "ThemeAccentBrush",
            GetThemeColor("TextPrimaryBrush", Color.Parse("#FCFCFC")));
        var primaryBrush = new SolidColorBrush(primaryColor);
        Foreground = primaryBrush;
        _iconBlock.Foreground = primaryBrush;
        _textBlock.Foreground = primaryBrush;
        if (_iconControl is IIconTintable tintable)
            tintable.SetIconTint(primaryBrush);
    }

    /// @brief Reapplies the current interaction-state styling.
    public void RefreshVisualState() => ApplyVisualState();
}
