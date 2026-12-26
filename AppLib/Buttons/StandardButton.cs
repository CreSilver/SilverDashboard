using Avalonia;
using Avalonia.Media;

namespace AppLib.Buttons;

/// @brief Provides the standard application button style.
/// @details Visual colors respond to the current theme and the enabled, active, hover, and press states.
public class StandardButton : AStandardButton
{
    /// @brief Creates a standard button with the default content spacing.
    /// @param text Text displayed by the button.
    public StandardButton(string text = "") : base(text)
    {
        Padding = new Thickness(10, 6);
        ApplyVisualState();
    }

    /// @brief Applies theme-aware colors for the current interaction state.
    protected override void ApplyVisualState()
    {
        var elevated = GetThemeColor("BgElevatedBrush", Color.Parse("#282828"));
        var divider = GetThemeColor("BorderDividerBrush", Color.Parse("#282828"));
        var textPrimary = GetThemeColor("TextPrimaryBrush", Color.Parse("#FCFCFC"));
        var textSecondary = GetThemeColor("TextSecondaryBrush", Color.Parse("#8A8A8A"));
        var selectedAccent = GetThemeColor("AccentBrush", Color.Parse("#2563EB"));
        var isDark = elevated.R < 128;

        if (!IsEnabled)
        {
            var dis = ShiftBrightness(elevated, isDark ? -10 : -16);
            Background = new SolidColorBrush(dis);
            BorderBrush = new SolidColorBrush(Color.FromArgb(
                100,
                textSecondary.R,
                textSecondary.G,
                textSecondary.B));
            Foreground = new SolidColorBrush(Color.FromArgb(
                160,
                textSecondary.R,
                textSecondary.G,
                textSecondary.B));
            LabelBlock.Foreground = Foreground;
            return;
        }

        var delta = IsPressed ? (isDark ? -10 : -20) : IsHovered ? (isDark ? 14 : -12) : 0;
        var bg = ShiftBrightness(elevated, delta);
        Background = new SolidColorBrush(bg);
        BorderBrush = AccentBorderBrush ?? new SolidColorBrush(IsActive ? selectedAccent : (IsHovered ? textSecondary : divider));
        Foreground = new SolidColorBrush(textPrimary);
        LabelBlock.Foreground = Foreground;
    }
}
