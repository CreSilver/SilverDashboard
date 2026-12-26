using Avalonia.Media;

namespace AppLib.Buttons;

/// @brief Defines the common content and state exposed by application buttons.
/// @details Implementations use these members to present text, icons, active state, and accent styling.
public interface IButton
{
    /// @brief Gets or sets the button label.
    string Text { get; set; }

    /// @brief Gets or sets the icon identifier displayed by the button.
    string Icon { get; set; }

    /// @brief Gets or sets whether the button represents the active item.
    bool IsActive { get; set; }

    /// @brief Gets or sets the optional brush used for the accent border.
    IBrush? AccentBorderBrush { get; set; }
}
