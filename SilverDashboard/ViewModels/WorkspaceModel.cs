using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace SilverDashboard.ViewModels;

/// @brief Owns the content host and manages the active workspace view.
public class WorkspaceModel : IViewModel, IDisposable
{
    private readonly Border _container;
    private readonly ContentControl _contentHost;

    public IWorkspaceContent? CurrentContent { get; private set; }
    public Control View => _container;

    /// @brief Creates the workspace display container.
    public WorkspaceModel()
    {
        _contentHost = new ContentControl
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch
        };

        // Pure display layer with NO header (OS desktop analogy)
        _container = new Border
        {
            CornerRadius = new CornerRadius(8),
            ClipToBounds = true,
            Child = _contentHost
        };
        _container.Bind(Border.BackgroundProperty, _container.GetResourceObservable("BgSurfaceBrush"));
    }

    /// @brief Initializes the workspace model; no additional setup is currently required.
    public void Initialize() { }

    /// @brief Requests deactivation of current content and displays the supplied content.
    /// @param content Workspace content to activate.
    /// @return True when the new content is active; false when current content vetoes deactivation.
    public bool SetContent(IWorkspaceContent content)
    {
        if (!ReferenceEquals(CurrentContent, content) &&
            CurrentContent != null &&
            !CurrentContent.OnDeactivated())
        {
            return false;
        }

        CurrentContent = content;
        content.OnActivated();
        if (ReferenceEquals(CurrentContent, content))
        {
            _contentHost.Content = content.GetView();
            return true;
        }

        return false;
    }

    /// @brief Deactivates current content and releases the workspace's visual references.
    public void Dispose()
    {
        CurrentContent?.OnDeactivated();
        CurrentContent = null;
        _contentHost.Content = null;
        _container.Child = null;
    }
}
