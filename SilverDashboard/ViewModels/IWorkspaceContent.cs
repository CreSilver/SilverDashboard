using Avalonia.Controls;
using Avalonia.Media;

namespace SilverDashboard.ViewModels;

/// @brief Defines content that can be activated and displayed in the workspace.
public interface IWorkspaceContent
{
    string Id { get; }
    string Title { get; }
    string Icon { get; }
    IBrush AccentBorderBrush { get; }
    /// @brief Gets the control representing this workspace content.
    /// @return View control to display in the workspace.
    Control GetView();

    /// @brief Notifies the content that it has become active.
    void OnActivated();

    /// @brief Requests deactivation and allows the content to prevent leaving.
    /// @return True when deactivation is allowed.
    bool OnDeactivated() => true;
}
