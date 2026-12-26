using System;
using AppLib.Buttons;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace AppLib.Modals;

/// @brief Full-window modal layout with a header, back action, and scrollable body.
public class FullScreenModal : Modals
{
    private readonly TextBlock _titleBlock;
    private readonly StackPanel _actionsPanel;
    private readonly ContentControl _bodyHost;
    private readonly OnlyIconButton _backButton;
    private Action? _backAction;

    public event EventHandler? BackRequested;

    /// @brief Creates and opens a full-screen modal with optional header actions.
    /// @param title Header title.
    /// @param body Content displayed in the scrollable body.
    /// @param backTooltip Tooltip for the back button.
    /// @param actionButtons Controls displayed at the right side of the header.
    public FullScreenModal(string title, Control body, string backTooltip = "Back", params Control[] actionButtons)
    {
        ModalTitle = title;

        this.Bind(BackgroundProperty, this.GetResourceObservable("BgCanvasBrush"));
        HorizontalAlignment = HorizontalAlignment.Stretch;
        VerticalAlignment = VerticalAlignment.Stretch;
        CornerRadius = new CornerRadius(8);
        Padding = new Thickness(16);

        _backButton = new OnlyIconButton("←", backTooltip);
        _backButton.Click += OnBackButtonClick;

        _titleBlock = new TextBlock
        {
            Text = title,
            FontSize = 20,
            FontWeight = FontWeight.SemiBold,
            VerticalAlignment = VerticalAlignment.Center
        };
        _titleBlock.Bind(TextBlock.ForegroundProperty, this.GetResourceObservable("TextPrimaryBrush"));

        var leftHeader = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 12,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { _backButton, _titleBlock }
        };

        _actionsPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            VerticalAlignment = VerticalAlignment.Center
        };
        foreach (var btn in actionButtons)
        {
            _actionsPanel.Children.Add(btn);
        }

        var header = new DockPanel
        {
            LastChildFill = false,
            Margin = new Thickness(0, 0, 0, 16)
        };
        DockPanel.SetDock(leftHeader, Dock.Left);
        DockPanel.SetDock(_actionsPanel, Dock.Right);
        header.Children.Add(leftHeader);
        header.Children.Add(_actionsPanel);

        var separator = new Border
        {
            Height = 2,
            Margin = new Thickness(0, 0, 0, 16)
        };
        separator.Bind(Border.BackgroundProperty, this.GetResourceObservable("BorderDividerBrush"));

        _bodyHost = new ContentControl
        {
            Content = body,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch
        };

        var scroll = new ScrollViewer
        {
            Content = _bodyHost,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto
        };

        var root = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,Auto,*")
        };
        Grid.SetRow(header, 0);
        Grid.SetRow(separator, 1);
        Grid.SetRow(scroll, 2);
        root.Children.Add(header);
        root.Children.Add(separator);
        root.Children.Add(scroll);

        Child = root;
        Open();
    }

    /// @brief Updates the modal title in both the header and base lifecycle state.
    /// @param title New title text.
    public void SetTitle(string title)
    {
        ModalTitle = title;
        _titleBlock.Text = title;
    }

    /// @brief Assigns the action invoked when the back button is selected.
    /// @param action Back-navigation action.
    public void SetBackAction(Action action)
    {
        _backAction = action;
    }

    /// @brief Sets a custom control for the back button icon.
    /// @param iconControl Custom icon control, or null to restore the default icon.
    public void SetBackIconControl(Control? iconControl)
    {
        _backButton.SetIconControl(iconControl);
    }

    /// @brief Replaces the content displayed in the scrollable body.
    /// @param body New body control.
    public void SetBody(Control body)
    {
        _bodyHost.Content = body;
    }

    /// @brief Closes the modal and releases its body, actions, and event handlers.
    public override void Close()
    {
        if (!IsOpen)
            return;

        base.Close();
        _bodyHost.Content = null;
        _actionsPanel.Children.Clear();
        _backAction = null;
        BackRequested = null;
        _backButton.Click -= OnBackButtonClick;
        _backButton.SetIconControl(null);
        Child = null;
    }

    /// @brief Raises the back request and invokes the configured action or closes the modal.
    private void OnBackButtonClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        BackRequested?.Invoke(this, EventArgs.Empty);
        if (_backAction != null)
            _backAction();
        else
            Close();
    }
}
