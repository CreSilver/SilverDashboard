using Avalonia.Media;

namespace AppLib.Buttons;

/// @brief Button styled to indicate a cancel or destructive action.
/// @details Uses the status-red theme color and adjusts the visual state for hover, press, and disabled states.
public class CancelButton : AStandardButton
{
    /// @brief Creates a cancel button.
    /// @param text Text displayed by the button.
    public CancelButton(string text = "Cancel") : base(text)
    {
        ApplyVisualState();
    }

    /// @brief Updates the button colors for its current interaction state.
    protected override void ApplyVisualState()
    {
        var baseRed = GetThemeColor("StatusRedBrush", Color.Parse("#FF6060"));
        var textColor = Color.Parse("#0F0F0F");

        if (!IsEnabled)
        {
            var disabledBg = ShiftBrightness(baseRed, -40);
            Background = new SolidColorBrush(disabledBg);
            BorderBrush = new SolidColorBrush(disabledBg);
            Foreground = new SolidColorBrush(GetThemeColor("TextSecondaryBrush", Color.Parse("#8A8A8A")));
            LabelBlock.Foreground = Foreground;
            return;
        }

        var bgColor = IsPressed
            ? ShiftBrightness(baseRed, -28)
            : IsHovered
                ? ShiftBrightness(baseRed, 14)
                : baseRed;

        Background = new SolidColorBrush(bgColor);
        BorderBrush = AccentBorderBrush ?? new SolidColorBrush(bgColor);
        Foreground = new SolidColorBrush(textColor);
        LabelBlock.Foreground = Foreground;
    }
}
