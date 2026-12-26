using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace AppLib.DragAndDrop;

/// @brief Displays and updates a visual snapshot while a drag is in progress.
/// @details Owns the temporary bitmap and preview control and releases them when hidden or disposed.
public sealed class DragDropPreview : IDisposable
{
    private readonly Canvas _host;
    private Border? _preview;
    private RenderTargetBitmap? _bitmap;

    /// @brief Creates a preview manager attached to the supplied canvas.
    /// @param host Canvas that hosts the floating drag preview.
    public DragDropPreview(Canvas host)
    {
        _host = host;
    }

    /// @brief Captures the source control and displays its preview near the pointer.
    /// @param source Control to capture.
    /// @param pointerEvent Pointer event providing the initial position.
    public void Show(Control source, PointerEventArgs pointerEvent)
    {
        Hide();

        var width = source.Bounds.Width;
        var height = source.Bounds.Height;
        if (width <= 0 || height <= 0)
            return;

        _bitmap = new RenderTargetBitmap(new PixelSize(
            Math.Max(1, (int)Math.Ceiling(width)),
            Math.Max(1, (int)Math.Ceiling(height))));
        _bitmap.Render(source);

        var image = new Image
        {
            Source = _bitmap,
            Width = width,
            Height = height,
            IsHitTestVisible = false
        };
        _preview = new Border
        {
            Child = image,
            Padding = new Thickness(1),
            BorderThickness = new Thickness(2),
            CornerRadius = new CornerRadius(7),
            Opacity = 0.94,
            IsHitTestVisible = false,
            BoxShadow = new BoxShadows(new BoxShadow
            {
                Blur = 12,
                OffsetX = 0,
                OffsetY = 4,
                Color = Color.FromArgb(80, 0, 0, 0)
            })
        };
        _preview.Bind(Border.BorderBrushProperty, _preview.GetResourceObservable("BorderFloatingBrush"));
        _host.Children.Add(_preview);
        Update(pointerEvent.GetPosition(_host));
    }

    /// @brief Moves the active preview to the current drag position.
    /// @param dragEvent Drag event providing the updated position.
    public void Update(DragEventArgs dragEvent)
    {
        if (_preview != null)
            Update(dragEvent.GetPosition(_host));
    }

    /// @brief Removes the preview and disposes its captured bitmap.
    public void Hide()
    {
        if (_preview != null)
        {
            _host.Children.Remove(_preview);
            _preview.Child = null;
            _preview = null;
        }

        _bitmap?.Dispose();
        _bitmap = null;
    }

    /// @brief Hides the preview and releases its resources.
    public void Dispose() => Hide();

    /// @brief Positions the preview with an offset from the pointer.
    /// @param position Pointer position in the host canvas.
    private void Update(Point position)
    {
        if (_preview == null)
            return;

        Canvas.SetLeft(_preview, position.X + 12);
        Canvas.SetTop(_preview, position.Y + 12);
    }
}
