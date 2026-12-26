using Avalonia.Media;

namespace AppLib.Buttons;

/// @brief Button styled to indicate an affirmative or confirmation action.
/// @details Uses the status-green theme color and adjusts the visual state for hover, press, and disabled states.
public class AllowButton : AStandardButton
{
    /// @brief Creates a confirmation button.
    /// @param text Text displayed by the button.
    public AllowButton(string text = "Confirm") : base(text)
    {
        ApplyVisualState();
    }

    /// @brief Updates the button colors for its current interaction state.
    protected override void ApplyVisualState()
    {
        var baseGreen = GetThemeColor("StatusGreenBrush", Color.Parse("#008744"));
        var textColor = Color.Parse("#FCFCFC");

        if (!IsEnabled)
        {
            var disabledBg = ShiftBrightness(baseGreen, -30);
            Background = new SolidColorBrush(disabledBg);
            BorderBrush = new SolidColorBrush(disabledBg);
            Foreground = new SolidColorBrush(GetThemeColor("TextSecondaryBrush", Color.Parse("#8A8A8A")));
            LabelBlock.Foreground = Foreground;
            return;
        }

        var bgColor = IsPressed
            ? ShiftBrightness(baseGreen, -24)
            : IsHovered
                ? ShiftBrightness(baseGreen, 16)
                : baseGreen;

        Background = new SolidColorBrush(bgColor);
        BorderBrush = AccentBorderBrush ?? new SolidColorBrush(bgColor);
        Foreground = new SolidColorBrush(textColor);
        LabelBlock.Foreground = Foreground;
    }
}
