using Avalonia.Controls;
using Avalonia.Controls.Primitives;

namespace AppLib.ContextMenus;

/// @brief Context menu positioned against the right edge of its target.
public class MenuContext : ContextMenu
{
    /// @brief Builds and displays the menu aligned to the bottom-right edge of a control.
    /// @param target Control to which the menu is anchored.
    public override void ShowAt(Control target)
    {
        var flyout = BuildFlyout();
        flyout.Placement = PlacementMode.BottomEdgeAlignedRight;
        flyout.ShowAt(target, false);
    }
}
