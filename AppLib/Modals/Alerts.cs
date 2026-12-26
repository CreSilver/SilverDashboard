using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace AppLib.Modals;

/// @brief Displays a transient error alert with a manual close action.
/// @details The alert closes automatically after its configured display duration.
public class Alerts : Modals
{
    private readonly DispatcherTimer _dismissTimer;
    private readonly Button _closeButton;

    /// @brief Creates, opens, and starts the dismissal timer for an alert.
    /// @param title Short alert heading.
    /// @param message Detailed alert text.
    /// @param durationMs Time in milliseconds before automatic dismissal.
    public Alerts(string title, string message, int durationMs = 4500)
    {
        ModalTitle = title;

        HorizontalAlignment = HorizontalAlignment.Center;
        VerticalAlignment = VerticalAlignment.Top;
        Margin = new Thickness(12, 12, 12, 0);
        Padding = new Thickness(14, 10);
        MinWidth = 280;
        MaxWidth = 520;
        CornerRadius = new CornerRadius(6);
        BorderThickness = new Thickness(2);

        this.Bind(BackgroundProperty, this.GetResourceObservable("BgAlertGlassBrush"));
        this.Bind(BorderBrushProperty, this.GetResourceObservable("StatusRedBrush"));
        BoxShadow = new BoxShadows(new BoxShadow
        {
            Blur = 12,
            OffsetX = 0,
            OffsetY = 4,
            Color = Color.FromArgb(64, 15, 15, 15)
        });

        var monoFont = new FontFamily("Consolas, JetBrains Mono, Liberation Mono, Monospace");

        var titleBlock = new TextBlock
        {
            Text = title,
            FontWeight = FontWeight.Bold,
            FontSize = 13,
            FontFamily = monoFont
        };
        titleBlock.Bind(TextBlock.ForegroundProperty, this.GetResourceObservable("TextPrimaryBrush"));

        var messageBlock = new TextBlock
        {
            Text = message,
            FontSize = 12,
            FontFamily = monoFont,
            TextWrapping = TextWrapping.Wrap
        };
        messageBlock.Bind(TextBlock.ForegroundProperty, this.GetResourceObservable("TextPrimaryBrush"));

        _closeButton = new Button
        {
            Content = "×",
            FontSize = 14,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(6, 0),
            VerticalAlignment = VerticalAlignment.Top,
            Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand)
        };
        _closeButton.Bind(Button.ForegroundProperty, this.GetResourceObservable("TextPrimaryBrush"));
        _closeButton.Click += OnCloseButtonClick;

        var textStack = new StackPanel
        {
            Spacing = 2,
            Children = { titleBlock, messageBlock }
        };

        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto")
        };
        Grid.SetColumn(textStack, 0);
        Grid.SetColumn(_closeButton, 1);
        grid.Children.Add(textStack);
        grid.Children.Add(_closeButton);

        Child = grid;

        _dismissTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(durationMs)
        };
        _dismissTimer.Tick += OnDismissTimerTick;

        Open();
        _dismissTimer.Start();
    }

    /// @brief Replaces the close button glyph with a custom icon control.
    /// @param iconControl Custom icon control, or null to restore the default glyph.
    public void SetCloseIconControl(Control? iconControl)
    {
        _closeButton.Content = iconControl;
        if (iconControl != null)
            _closeButton.Padding = new Thickness(6);
        else
            _closeButton.Content = "×";
    }

    /// @brief Stops dismissal callbacks, closes the alert, and releases its controls.
    public override void Close()
    {
        if (!IsOpen)
            return;

        _dismissTimer.Stop();
        _dismissTimer.Tick -= OnDismissTimerTick;
        _closeButton.Click -= OnCloseButtonClick;
        base.Close();
        _closeButton.Content = null;
        Child = null;
    }

    /// @brief Closes the alert in response to its close button.
    private void OnCloseButtonClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => Close();

    /// @brief Closes the alert when its dismissal timer expires.
    private void OnDismissTimerTick(object? sender, EventArgs e)
    {
        _dismissTimer.Stop();
        Close();
    }
}
