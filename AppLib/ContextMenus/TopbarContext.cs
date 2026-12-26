using Avalonia.Controls;
using Avalonia.Controls.Primitives;

namespace AppLib.ContextMenus;

/// @brief Context menu positioned against the left edge of its target.
public class TopbarContext : ContextMenu
{
    /// @brief Builds and displays the menu aligned to the bottom-left edge of a control.
    /// @param target Control to which the menu is anchored.
    public override void ShowAt(Control target)
    {
        var flyout = BuildFlyout();
        flyout.Placement = PlacementMode.BottomEdgeAlignedLeft;
        flyout.ShowAt(target, false);
    }
}
