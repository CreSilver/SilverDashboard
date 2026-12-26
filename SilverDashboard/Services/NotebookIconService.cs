using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using SkiaSharp;
using Svg.Skia;
using SilverDashboard.Core;

namespace SilverDashboard.Services;

/// @brief Resolves notebook icon identifiers and caches rendered icon bitmaps.
public static class NotebookIconService
{
    private const int IconSize = 64;
    private static readonly Dictionary<(string Name, bool Colored, SKColor Tint), Bitmap> BitmapCache = new();
    private static readonly IReadOnlyDictionary<string, string> LegacyIconNames = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["📷"] = "camera",
        ["🎮"] = "controller",
        ["📁"] = "folder",
        ["🏠"] = "house",
        ["💻"] = "laptop",
        ["✉️"] = "mail",
        ["📝"] = "note",
        ["✏️"] = "pencil",
        ["📓"] = "note",
        ["📚"] = "folder",
        ["💡"] = "house",
        ["🎯"] = "controller",
        ["🗂"] = "folder",
        ["🧪"] = "camera",
        ["🛠"] = "controller",
        ["🎨"] = "pencil",
        ["🎵"] = "note",
        ["💼"] = "laptop",
        ["📌"] = "pencil"
    };

    /// @brief Maps a current or legacy icon identifier to a supported notebook icon.
    /// @param iconName Stored icon identifier, including legacy emoji values.
    /// @return Supported icon name, falling back to the first configured notebook icon.
    public static string NormalizeIconName(string? iconName)
    {
        if (string.IsNullOrWhiteSpace(iconName))
            return Setting.NotebookIcons[0];
        if (Setting.NotebookIcons.Contains(iconName, StringComparer.Ordinal))
            return iconName;
        if (LegacyIconNames.TryGetValue(iconName, out var replacement))
            return replacement;
        return Setting.NotebookIcons[0];
    }

    /// @brief Loads a notebook icon bitmap, applying configured color mode and caching colored icons.
    /// @param iconName Stored icon identifier.
    /// @param colored Whether to use colored assets; null uses the current setting.
    /// @return Rendered notebook icon bitmap.
    /// @throws InvalidDataException If the selected SVG cannot be loaded, rendered, or encoded.
    public static Bitmap GetBitmap(string? iconName, bool? colored = null)
    {
        var normalizedName = NormalizeIconName(iconName);
        var useColored = colored ?? Setting.ColoredNotebookIcons;
        var colorFolder = useColored ? "colored" : "monochrome";
        var uri = new Uri($"avares://SilverDashboard/Assets/icons/dash/{colorFolder}/{normalizedName}.svg");
        if (!useColored)
            return SvgIconRenderer.GetBitmap(uri.ToString());

        var key = (normalizedName, useColored, SKColors.Transparent);
        if (BitmapCache.TryGetValue(key, out var cached))
            return cached;

        using var stream = AssetLoader.Open(uri);
        using var svg = new SKSvg();
        var picture = svg.Load(stream)
            ?? throw new InvalidDataException($"Unable to load notebook SVG icon '{normalizedName}'.");
        var bounds = picture.CullRect;
        if (bounds.Width <= 0 || bounds.Height <= 0)
            throw new InvalidDataException($"Notebook SVG icon '{normalizedName}' has invalid dimensions.");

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

        using var image = SKImage.FromBitmap(bitmap);
        using var png = image.Encode(SKEncodedImageFormat.Png, 100)
            ?? throw new InvalidDataException($"Unable to encode notebook SVG icon '{normalizedName}'.");
        using var imageStream = new MemoryStream(png.ToArray());
        var result = new Bitmap(imageStream);
        BitmapCache.Add(key, result);
        return result;
    }
}
