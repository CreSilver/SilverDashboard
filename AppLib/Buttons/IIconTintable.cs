using Avalonia.Media;

namespace AppLib.Buttons;

/// @brief Represents a control whose icon color can be changed.
public interface IIconTintable
{
    /// @brief Applies a tint to the icon.
    /// @param brush Brush providing the icon tint.
    void SetIconTint(IBrush brush);
}
