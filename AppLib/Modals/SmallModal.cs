using System;
using AppLib.Buttons;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace AppLib.Modals;

/// @brief Modal dialog sized for focused forms, confirmations, and messages.
public class SmallModal : Modals
{
    public bool CanCloseOnBackdrop { get; set; } = true;

    /// @brief Closes the dialog and releases its content control.
    public override void Close()
    {
        if (!IsOpen)
            return;

        base.Close();
        Child = null;
    }

    /// @brief Creates and opens a modal with a title, body, and optional action buttons.
    /// @param title Dialog title.
    /// @param body Content displayed in the dialog body.
    /// @param minWidth Minimum dialog width.
    /// @param maxWidth Maximum dialog width.
    /// @param buttons Action controls displayed along the bottom edge.
    public SmallModal(string title, Control body, double minWidth = 380, double maxWidth = 560, params Control[] buttons)
    {
        ModalTitle = title;

        HorizontalAlignment = HorizontalAlignment.Center;
        VerticalAlignment = VerticalAlignment.Center;
        MinWidth = minWidth;
        MaxWidth = maxWidth;
        CornerRadius = new CornerRadius(8);
        BorderThickness = new Thickness(2);
        Padding = new Thickness(16);

        this.Bind(BackgroundProperty, this.GetResourceObservable("BgCanvasBrush"));
        this.Bind(BorderBrushProperty, this.GetResourceObservable("BorderFloatingBrush"));
        BoxShadow = new BoxShadows(new BoxShadow
        {
            Blur = 24,
            OffsetX = 0,
            OffsetY = 8,
            Color = Color.FromArgb(64, 15, 15, 15)
        });

        var titleBlock = new TextBlock
        {
            Text = title,
            FontSize = 18,
            FontWeight = FontWeight.SemiBold,
            Margin = new Thickness(0, 0, 0, 12)
        };
        titleBlock.Bind(TextBlock.ForegroundProperty, this.GetResourceObservable("TextPrimaryBrush"));

        var layout = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,*,Auto")
        };

        Grid.SetRow(titleBlock, 0);
        layout.Children.Add(titleBlock);

        var bodyContainer = new Border
        {
            Child = body,
            Margin = new Thickness(0, 0, 0, 16)
        };
        Grid.SetRow(bodyContainer, 1);
        layout.Children.Add(bodyContainer);

        var buttonsPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 8
        };
        foreach (var button in buttons)
        {
            buttonsPanel.Children.Add(button);
        }
        Grid.SetRow(buttonsPanel, 2);
        layout.Children.Add(buttonsPanel);

        Child = layout;
        Open();
    }

    /// @brief Creates a confirmation dialog with confirm and cancel actions.
    /// @param title Dialog title.
    /// @param message Confirmation message.
    /// @param confirmText Label for the confirm button.
    /// @param cancelText Label for the cancel button.
    /// @param onConfirm Action invoked when confirmation is selected.
    /// @param onCancel Optional action invoked when cancellation is selected.
    /// @return An opened confirmation dialog.
    public static SmallModal CreateConfirm(
        string title,
        string message,
        string confirmText,
        string cancelText,
        Action onConfirm,
        Action? onCancel = null)
    {
        var text = new TextBlock
        {
            Text = message,
            TextWrapping = TextWrapping.Wrap,
            FontSize = 13
        };

        SmallModal? modal = null;

        var cancelBtn = new CancelButton(cancelText);
        cancelBtn.Click += (_, _) =>
        {
            onCancel?.Invoke();
            modal?.Close();
        };

        var confirmBtn = new AllowButton(confirmText);
        confirmBtn.Click += (_, _) =>
        {
            onConfirm();
            modal?.Close();
        };

        modal = new SmallModal(title, text, 360, 480, cancelBtn, confirmBtn);
        text.Bind(TextBlock.ForegroundProperty, modal.GetResourceObservable("TextPrimaryBrush"));
        return modal;
    }

    /// @brief Creates an information dialog with a single acknowledgement action.
    /// @param title Dialog title.
    /// @param message Information displayed in the dialog.
    /// @param okText Label for the acknowledgement button.
    /// @param onOk Optional action invoked before the dialog closes.
    /// @return An opened information dialog.
    public static SmallModal CreateInfo(string title, string message, string okText, Action? onOk = null)
    {
        var text = new TextBlock
        {
            Text = message,
            TextWrapping = TextWrapping.Wrap,
            FontSize = 13
        };

        SmallModal? modal = null;
        var okBtn = new ModalButton(okText);
        okBtn.Click += (_, _) =>
        {
            onOk?.Invoke();
            modal?.Close();
        };

        modal = new SmallModal(title, text, 360, 480, okBtn);
        text.Bind(TextBlock.ForegroundProperty, modal.GetResourceObservable("TextPrimaryBrush"));
        return modal;
    }
}
