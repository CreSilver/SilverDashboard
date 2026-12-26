using Avalonia;
using Avalonia.Media;

namespace AppLib.Buttons;

/// @brief Provides a compact button style for window and application top bars.
public class TopBarButton : AStandardButton
{
    /// @brief Creates a top-bar button.
    /// @param text Text displayed by the button.
    public TopBarButton(string text = "") : base(text)
    {
        Padding = new Thickness(10, 6);
        ApplyVisualState();
    }

    /// @brief Applies theme-aware colors for the current interaction state.
    protected override void ApplyVisualState()
    {
        var baseBg = GetThemeColor("BgElevatedBrush", Color.Parse("#282828"));
        var hoverBg = GetThemeColor("ButtonHoverTintBrush", Color.FromArgb(20, 252, 252, 252));
        var pressedBg = GetThemeColor("ButtonPressedTintBrush", Color.FromArgb(36, 252, 252, 252));
        var textPrimary = GetThemeColor("TextPrimaryBrush", Color.Parse("#FCFCFC"));
        var textSecondary = GetThemeColor("TextSecondaryBrush", Color.Parse("#8A8A8A"));

        if (!IsEnabled)
        {
            Background = new SolidColorBrush(Color.FromArgb(0, baseBg.R, baseBg.G, baseBg.B));
            BorderBrush = new SolidColorBrush(Color.FromArgb(0, baseBg.R, baseBg.G, baseBg.B));
            Foreground = new SolidColorBrush(textSecondary);
            LabelBlock.Foreground = Foreground;
            return;
        }

        var bg = IsPressed ? pressedBg : (IsHovered || IsActive ? hoverBg : Color.FromArgb(0, baseBg.R, baseBg.G, baseBg.B));
        Background = new SolidColorBrush(bg);
        BorderBrush = IsActive
            ? (AccentBorderBrush ?? new SolidColorBrush(GetThemeColor("BorderHighlightBrush", Color.FromArgb(40, 252, 252, 252))))
            : new SolidColorBrush(bg);
        Foreground = new SolidColorBrush(IsActive || IsHovered ? textPrimary : textSecondary);
        LabelBlock.Foreground = Foreground;
    }
}
