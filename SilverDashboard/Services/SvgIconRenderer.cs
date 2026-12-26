using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Xml.Linq;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Styling;
using SkiaSharp;
using Svg.Skia;
using SilverDashboard.Core;

namespace SilverDashboard.Services;

/// @brief Loads SVG assets, normalizes their drawing, and caches tinted bitmap results.
public static class SvgIconRenderer
{
    private const int IconSize = 64;
    private static readonly Dictionary<(string Uri, SKColor Tint), Bitmap> Cache = new();

    /// @brief Loads an SVG asset using the current theme text color as its tint.
    /// @param assetUri Avalonia asset URI identifying the SVG.
    /// @return Rendered bitmap for the SVG and current theme color.
    public static Bitmap GetBitmap(string assetUri)
    {
        return GetBitmap(assetUri, GetThemeTextColor());
    }

    /// @brief Loads an SVG asset rendered in the supplied tint color.
    /// @param assetUri Avalonia asset URI identifying the SVG.
    /// @param color Tint applied to non-transparent SVG pixels.
    /// @return Rendered bitmap for the SVG and tint.
    public static Bitmap GetBitmap(string assetUri, Color color)
    {
        return GetBitmap(assetUri, new SKColor(color.R, color.G, color.B, color.A));
    }

    /// @brief Resolves, normalizes, renders, tints, and caches an SVG bitmap.
    /// @param assetUri Avalonia asset URI identifying the SVG.
    /// @param tint Tint applied to non-transparent pixels.
    /// @return Cached or newly rendered bitmap.
    /// @throws InvalidDataException If the SVG is invalid or cannot be encoded.
    private static Bitmap GetBitmap(string assetUri, SKColor tint)
    {
        var key = (assetUri, tint);
        if (Cache.TryGetValue(key, out var cached))
            return cached;

        using var source = AssetLoader.Open(new Uri(assetUri));
        using var normalized = PrepareSvg(source);
        using var svg = new SKSvg();
        var picture = svg.Load(normalized)
            ?? throw new InvalidDataException($"Unable to load SVG asset '{assetUri}'.");
        var bounds = picture.CullRect;
        if (bounds.Width <= 0 || bounds.Height <= 0)
            throw new InvalidDataException($"SVG asset '{assetUri}' has invalid dimensions.");

        using var bitmap = new SKBitmap(IconSize, IconSize, SKColorType.Rgba8888, SKAlphaType.Premul);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.Transparent);
            var scale = Math.Min(IconSize / bounds.Width, IconSize / bounds.Height);
            canvas.Translate((IconSize - bounds.Width * scale) / 2, (IconSize - bounds.Height * scale) / 2);
            canvas.Scale(scale);
            canvas.Translate(-bounds.Left, -bounds.Top);
            canvas.DrawPicture(picture);
        }

        TintBitmap(bitmap, tint);
        using var image = SKImage.FromBitmap(bitmap);
        using var png = image.Encode(SKEncodedImageFormat.Png, 100)
            ?? throw new InvalidDataException($"Unable to encode SVG asset '{assetUri}'.");
        using var imageStream = new MemoryStream(png.ToArray());
        var result = new Bitmap(imageStream);
        Cache.Add(key, result);
        return result;
    }

    /// @brief Resolves the primary text color for the currently selected theme.
    /// @return Skia color for theme text, using a theme-specific fallback when no resource is available.
    public static SKColor GetThemeTextColor()
    {
        var theme = Setting.Theme switch
        {
            "Dark" => ThemeVariant.Dark,
            "Light" => ThemeVariant.Light,
            _ => ThemeVariant.Default
        };

        if (Application.Current?.TryGetResource("TextPrimaryBrush", theme, out var resource) == true &&
            resource is SolidColorBrush brush)
        {
            var color = brush.Color;
            return new SKColor(color.R, color.G, color.B);
        }

        return string.Equals(Setting.Theme, "Light", StringComparison.OrdinalIgnoreCase)
            ? new SKColor(15, 15, 15)
            : new SKColor(252, 252, 252);
    }

    /// @brief Normalizes SVG dimensions and shape fills before rasterization.
    /// @param source Stream containing SVG markup.
    /// @return Stream containing normalized SVG markup.
    /// @throws InvalidDataException If the SVG has no root element.
    private static MemoryStream PrepareSvg(Stream source)
    {
        var document = XDocument.Load(source);
        var root = document.Root
            ?? throw new InvalidDataException("SVG has no root element.");

        root.SetAttributeValue("style", null);
        root.SetAttributeValue("class", null);
        if (root.Attribute("viewBox")?.Value is { } viewBox)
        {
            var dimensions = viewBox.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (dimensions.Length == 4 &&
                float.TryParse(dimensions[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var width) &&
                float.TryParse(dimensions[3], NumberStyles.Float, CultureInfo.InvariantCulture, out var height) &&
                width > 0 && height > 0)
            {
                root.SetAttributeValue("width", width.ToString(CultureInfo.InvariantCulture));
                root.SetAttributeValue("height", height.ToString(CultureInfo.InvariantCulture));
            }
        }

        var shapeNames = new HashSet<string>(StringComparer.Ordinal)
        {
            "path", "circle", "ellipse", "line", "polygon", "polyline", "rect"
        };
        foreach (var shape in root.DescendantsAndSelf())
        {
            if (!shapeNames.Contains(shape.Name.LocalName))
                continue;

            shape.SetAttributeValue("style", null);
            shape.SetAttributeValue("fill", "#000000");
        }

        return new MemoryStream(Encoding.UTF8.GetBytes(document.ToString(SaveOptions.DisableFormatting)));
    }

    /// @brief Replaces each non-transparent pixel's RGB channels with the tint.
    /// @param bitmap Bitmap whose pixels are updated in place.
    /// @param tint Tint color; source pixel alpha is retained.
    private static void TintBitmap(SKBitmap bitmap, SKColor tint)
    {
        for (var y = 0; y < bitmap.Height; y++)
        {
            for (var x = 0; x < bitmap.Width; x++)
            {
                var pixel = bitmap.GetPixel(x, y);
                if (pixel.Alpha > 0)
                    bitmap.SetPixel(x, y, new SKColor(tint.Red, tint.Green, tint.Blue, pixel.Alpha));
            }
        }
    }
}
