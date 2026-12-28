using System;
using Avalonia.Media;

namespace AppLib.Switches;

/// @brief Defines the common selection state and styling contract for segmented switch controls.
public interface ISwich
{
    /// @brief Gets or sets the zero-based index of the currently selected option.
    int SelectedIndex { get; set; }

    /// @brief Gets or sets the optional brush used to highlight the active segment border.
    IBrush? AccentBorderBrush { get; set; }

    /// @brief Gets the total number of options in the switch.
    int ItemCount { get; }

    /// @brief Raised when the selected option index changes.
    event EventHandler<int>? SelectedIndexChanged;
}
