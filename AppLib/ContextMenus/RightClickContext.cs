using Avalonia.Controls;

namespace AppLib.ContextMenus;

/// @brief Context menu helpers for text-box editing commands.
public class RightClickContext : ContextMenu
{
    /// @brief Creates a localized text-edit menu with cut, copy, paste, and select-all commands.
    /// @param textBox Text box whose content and selection determine command availability.
    /// @param cutLabel Display label for the cut command.
    /// @param copyLabel Display label for the copy command.
    /// @param pasteLabel Display label for the paste command.
    /// @param selectAllLabel Display label for the select-all command.
    /// @return A configured context menu for the supplied text box.
    public static RightClickContext ForTextBox(TextBox textBox, string cutLabel, string copyLabel, string pasteLabel, string selectAllLabel)
    {
        var menu = new RightClickContext();
        menu.AddItem(cutLabel, () => textBox.Cut(), "Ctrl+X", isEnabled: !textBox.IsReadOnly && !string.IsNullOrEmpty(textBox.SelectedText))
            .AddItem(copyLabel, () => textBox.Copy(), "Ctrl+C", isEnabled: !string.IsNullOrEmpty(textBox.SelectedText))
            .AddItem(pasteLabel, () => textBox.Paste(), "Ctrl+V", isEnabled: !textBox.IsReadOnly)
            .AddSeparator()
            .AddItem(selectAllLabel, () => textBox.SelectAll(), "Ctrl+A");
        return menu;
    }

    /// @brief Replaces the default context menu behavior with the localized editing menu.
    /// @param textBox Text box that receives the right-click behavior.
    /// @param cutLabel Display label for the cut command.
    /// @param copyLabel Display label for the copy command.
    /// @param pasteLabel Display label for the paste command.
    /// @param selectAllLabel Display label for the select-all command.
    public static void ApplyToTextBox(TextBox textBox, string cutLabel = "Cut", string copyLabel = "Copy", string pasteLabel = "Paste", string selectAllLabel = "Select All")
    {
        textBox.ContextFlyout = null;
        textBox.ContextMenu = null;
        textBox.PointerPressed += (_, e) =>
        {
            if (e.GetCurrentPoint(textBox).Properties.IsRightButtonPressed)
            {
                e.Handled = true;
                var menu = ForTextBox(textBox, cutLabel, copyLabel, pasteLabel, selectAllLabel);
                menu.ShowAt(textBox);
            }
        };
    }
}
