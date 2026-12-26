using Avalonia;
using Avalonia.Media;

namespace AppLib.Buttons;

/// @brief Provides the standard secondary-button style used in modal dialogs.
public class ModalButton : AStandardButton
{
    /// @brief Creates a modal button with modal-appropriate padding and minimum width.
    /// @param text Text displayed by the button.
    public ModalButton(string text = "") : base(text)
    {
        Padding = new Thickness(14, 6);
        MinWidth = 80;
        ApplyVisualState();
    }

    /// @brief Applies theme-aware colors for enabled, disabled, hovered, pressed, and active states.
    protected override void ApplyVisualState()
    {
        var elevated = GetThemeColor("BgElevatedBrush", Color.Parse("#282828"));
        var divider = GetThemeColor("BorderDividerBrush", Color.Parse("#282828"));
        var textPrimary = GetThemeColor("TextPrimaryBrush", Color.Parse("#FCFCFC"));
        var textSecondary = GetThemeColor("TextSecondaryBrush", Color.Parse("#8A8A8A"));
        var isDark = elevated.R < 128;

        if (!IsEnabled)
        {
            var dis = ShiftBrightness(elevated, isDark ? -12 : -18);
            Background = new SolidColorBrush(dis);
            BorderBrush = new SolidColorBrush(dis);
            Foreground = new SolidColorBrush(textSecondary);
            LabelBlock.Foreground = Foreground;
            return;
        }

        var delta = IsPressed ? (isDark ? -12 : -22) : IsHovered ? (isDark ? 14 : -12) : 0;
        var bg = ShiftBrightness(elevated, delta);
        Background = new SolidColorBrush(bg);
        BorderBrush = AccentBorderBrush ?? new SolidColorBrush(IsHovered || IsActive ? textSecondary : divider);
        Foreground = new SolidColorBrush(textPrimary);
        LabelBlock.Foreground = Foreground;
    }
}
