using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using AppLib.Buttons;

namespace SilverDashboard.Services;

/// @brief Creates Avalonia controls for the application's bundled SVG icons.
public static class AppIconService
{
    private static readonly HashSet<string> AvailableIcons = new(StringComparer.Ordinal)
    {
        "arrow_up", "bold", "checkmark", "close", "context_horizontal", "context_vertical", "drag_and_drop", "image",
        "daynight_cycle", "loading", "lock_lock", "lock_unlock", "moon", "next", "note", "pause",
        "italic", "palette", "pin", "play", "refresh-restart", "save", "setting", "sun",
        "text_align_cent", "text_align_side", "trash"
    };

    /// @brief Creates a control for a named icon from the application icon set.
    /// @param iconName Name of a supported bundled icon.
    /// @param size Width and height of the resulting control.
    /// @param rotation Optional rotation in degrees.
    /// @return An image control displaying the requested icon.
    /// @throws ArgumentOutOfRangeException If iconName is not in the supported icon set.
    public static SvgIconImage CreateImage(string iconName, double size, double rotation = 0)
    {
        if (!AvailableIcons.Contains(iconName))
            throw new ArgumentOutOfRangeException(nameof(iconName), iconName, "Unknown application icon.");

        var uri = $"avares://SilverDashboard/Assets/icons/app/{iconName}.svg";
        return CreateImageFromAssetUri(uri, size, rotation);
    }

    /// @brief Creates an icon control from an Avalonia asset URI.
    /// @param assetUri URI of the SVG asset.
    /// @param size Width and height of the resulting control.
    /// @param rotation Optional rotation in degrees.
    /// @return An image control for the supplied asset.
    public static SvgIconImage CreateImageFromAssetUri(string assetUri, double size, double rotation = 0)
    {
        return new SvgIconImage(assetUri, size, rotation);
    }
}

/// @brief Displays a rendered SVG asset and supports foreground tinting.
public sealed class SvgIconImage : Image, IIconTintable
{
    private readonly string _assetUri;

    /// @brief Loads an SVG asset and configures its display size and rotation.
    /// @param assetUri URI of the SVG asset.
    /// @param size Width and height of the image.
    /// @param rotation Optional rotation in degrees.
    public SvgIconImage(string assetUri, double size, double rotation = 0)
    {
        _assetUri = assetUri;
        Source = SvgIconRenderer.GetBitmap(assetUri);
        Width = size;
        Height = size;
        Stretch = Stretch.Uniform;
        VerticalAlignment = VerticalAlignment.Center;
        HorizontalAlignment = HorizontalAlignment.Center;

        if (rotation != 0)
        {
            RenderTransformOrigin = new RelativePoint(0.5, 0.5, RelativeUnit.Relative);
            RenderTransform = new RotateTransform(rotation);
        }
    }

    /// @brief Re-renders the SVG using the supplied solid color.
    /// @param brush Solid brush used to tint the icon.
    /// @throws ArgumentException If brush is not a SolidColorBrush.
    public void SetIconTint(IBrush brush)
    {
        if (brush is not SolidColorBrush solidColorBrush)
            throw new ArgumentException("SVG icon tint must be a solid color brush.", nameof(brush));

        Source = SvgIconRenderer.GetBitmap(_assetUri, solidColorBrush.Color);
    }
}
