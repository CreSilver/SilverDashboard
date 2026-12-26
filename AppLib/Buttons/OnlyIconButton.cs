using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace AppLib.Buttons;

/// @brief Sidebar button that displays an icon and exposes its text as a tooltip.
public class OnlyIconButton : ASpecialButton
{
    private readonly TextBlock _iconBlock;
    private Control? _iconControl;

    /// @brief Creates an icon-only button.
    /// @param icon Initial icon identifier.
    /// @param tooltip Text shown when the pointer rests over the button.
    public OnlyIconButton(string icon = "", string tooltip = "") : base(icon, tooltip)
    {
        _iconBlock = new TextBlock
        {
            Text = icon,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
            TextAlignment = TextAlignment.Center
        };

        Content = _iconBlock;
        HorizontalContentAlignment = HorizontalAlignment.Center;
        ToolTip.SetTip(this, string.IsNullOrEmpty(tooltip) ? null : tooltip);
        ApplyDensity();
        ApplyVisualState();
    }

    /// @brief Refreshes the icon glyph and tooltip from the button properties.
    protected override void UpdateContent()
    {
        _iconBlock.Text = Icon;
        ToolTip.SetTip(this, string.IsNullOrEmpty(Text) ? null : Text);
    }

    /// @brief Applies the selected compact or classic button dimensions.
    protected override void ApplyDensity()
    {
        if (Density == SidebarButtonDensity.Compact)
        {
            Width = 28;
            Height = 28;
            Padding = new Thickness(4);
            _iconBlock.FontSize = 14;
            if (_iconControl != null)
            {
                _iconControl.Width = 16;
                _iconControl.Height = 16;
            }
        }
        else
        {
            Width = 36;
            Height = 36;
            Padding = new Thickness(6);
            _iconBlock.FontSize = 18;
            if (_iconControl != null)
            {
                _iconControl.Width = 20;
                _iconControl.Height = 20;
            }
        }
    }

    /// @brief Replaces the icon glyph with a custom control, if supplied.
    /// @param iconControl Custom icon control, or null to restore the glyph.
    public void SetIconControl(Control? iconControl)
    {
        _iconControl = iconControl;
        if (_iconControl == null)
        {
            Content = _iconBlock;
            _iconBlock.IsVisible = true;
            return;
        }

        _iconBlock.IsVisible = false;
        _iconControl.VerticalAlignment = VerticalAlignment.Center;
        _iconControl.HorizontalAlignment = HorizontalAlignment.Center;
        Content = _iconControl;
        ApplyDensity();
        if (Foreground is { } foreground)
            ApplyForeground(foreground);
    }

    /// @brief Applies the foreground brush to the glyph and any tintable icon.
    /// @param brush Brush to apply.
    protected override void ApplyForeground(IBrush brush)
    {
        _iconBlock.Foreground = brush;
        if (_iconControl is IIconTintable tintable)
            tintable.SetIconTint(brush);
    }
}
