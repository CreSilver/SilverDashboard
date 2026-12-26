using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.Versioning;
using System.Text.RegularExpressions;
using Avalonia.Media.Imaging;
using SkiaSharp;
using Svg.Skia;
using AvaloniaBitmap = Avalonia.Media.Imaging.Bitmap;

namespace SilverDashboard.Services;

/// @brief Loads, normalizes, and converts icons for quick-launch applications.
/// @details Uses platform-specific target-icon discovery where available and emits normalized PNG data.
public static class QuickAppIconService
{
    private const int IconSize = 64;

    /// @brief Loads a supported image file and normalizes it to a square PNG icon.
    /// @param path Path to a PNG, JPEG, or SVG file.
    /// @return Normalized PNG bytes, or null for an unsupported extension or invalid image.
    public static byte[]? LoadIconFile(string path)
    {
        var extension = Path.GetExtension(path);
        if (!new[] { ".png", ".jpg", ".jpeg", ".svg" }.Contains(extension, StringComparer.OrdinalIgnoreCase))
            return null;

        using var stream = File.OpenRead(path);
        return Normalize(stream, extension.Equals(".svg", StringComparison.OrdinalIgnoreCase));
    }

    /// @brief Attempts to load the icon associated with an executable on the current platform.
    /// @param path Executable path or command target.
    /// @return Normalized PNG bytes when a target icon is found; otherwise, null.
    public static byte[]? LoadTargetIcon(string path)
    {
        if (OperatingSystem.IsWindows())
            return LoadWindowsIcon(path);
        if (OperatingSystem.IsLinux())
            return LoadLinuxIcon(path);
        return null;
    }

    /// @brief Converts icon bytes into an Avalonia bitmap.
    /// @param iconData Encoded image bytes.
    /// @return Decoded bitmap, or null when the bytes are empty or invalid.
    public static AvaloniaBitmap? CreateBitmap(byte[]? iconData)
    {
        if (iconData == null || iconData.Length == 0)
            return null;

        try
        {
            using var stream = new MemoryStream(iconData);
            return new AvaloniaBitmap(stream);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException)
        {
            return null;
        }
    }

    [SupportedOSPlatform("windows")]
    /// @brief Extracts and normalizes the associated Windows executable icon.
    /// @param path Executable path.
    /// @return Normalized PNG bytes, or null when no icon is available.
    private static byte[]? LoadWindowsIcon(string path)
    {
        if (!File.Exists(path))
            return null;

        using var icon = Icon.ExtractAssociatedIcon(path);
        using var bitmap = icon?.ToBitmap();
        if (bitmap == null)
            return null;

        using var stream = new MemoryStream();
        bitmap.Save(stream, ImageFormat.Png);
        stream.Position = 0;
        return Normalize(stream, false);
    }

    /// @brief Finds a matching Linux desktop entry and loads its referenced icon.
    /// @param path Executable path or command name.
    /// @return Normalized PNG bytes, or null when no matching desktop icon is found.
    private static byte[]? LoadLinuxIcon(string path)
    {
        var executable = Path.GetFileNameWithoutExtension(path);
        if (string.IsNullOrWhiteSpace(executable))
            executable = Path.GetFileName(path);

        foreach (var desktopFile in GetDesktopFiles())
        {
            string[] lines;
            try
            {
                lines = File.ReadAllLines(desktopFile);
            }
            catch (IOException)
            {
                continue;
            }

            var execLine = lines.FirstOrDefault(line => line.StartsWith("Exec=", StringComparison.Ordinal));
            if (execLine == null || !ExecMatches(execLine[5..], executable))
                continue;

            var iconLine = lines.FirstOrDefault(line => line.StartsWith("Icon=", StringComparison.Ordinal));
            if (iconLine == null)
                continue;

            var iconPath = FindLinuxIcon(iconLine[5..].Trim());
            if (iconPath == null)
                continue;

            using var stream = File.OpenRead(iconPath);
            return Normalize(stream, Path.GetExtension(iconPath).Equals(".svg", StringComparison.OrdinalIgnoreCase));
        }

        return null;
    }

    /// @brief Enumerates standard per-user and system directories for desktop entries.
    /// @return Paths of discovered .desktop files.
    private static string[] GetDesktopFiles()
    {
        var roots = new[]
        {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "share", "applications"),
            "/usr/local/share/applications",
            "/usr/share/applications"
        };

        return roots
            .Where(Directory.Exists)
            .SelectMany(root => EnumerateFilesSafely(root, "*.desktop"))
            .ToArray();
    }

    /// @brief Recursively enumerates matching files while skipping inaccessible directories.
    /// @param root Directory where traversal begins.
    /// @param pattern File-name pattern passed to directory enumeration.
    /// @return Matching file paths found under root.
    private static IEnumerable<string> EnumerateFilesSafely(string root, string pattern)
    {
        var directories = new Stack<string>();
        directories.Push(root);

        while (directories.Count > 0)
        {
            var directory = directories.Pop();
            string[] files;
            string[] children;
            try
            {
                files = Directory.GetFiles(directory, pattern);
                children = Directory.GetDirectories(directory);
            }
            catch (IOException)
            {
                continue;
            }
            catch (UnauthorizedAccessException)
            {
                continue;
            }

            foreach (var file in files)
                yield return file;
            foreach (var child in children)
                directories.Push(child);
        }
    }

    /// @brief Compares the executable token in a desktop entry with a target name.
    /// @param exec Desktop entry Exec field contents.
    /// @param executable Target executable name without its extension.
    /// @return True when the executable tokens match case-insensitively.
    private static bool ExecMatches(string exec, string executable)
    {
        var match = Regex.Match(exec.Trim(), "^(?:\"([^\"]+)\"|'([^']+)'|(\\S+))");
        var command = match.Groups.Cast<Group>().Skip(1).FirstOrDefault(group => group.Success)?.Value;
        return command != null &&
               string.Equals(Path.GetFileNameWithoutExtension(command), executable, StringComparison.OrdinalIgnoreCase);
    }

    /// @brief Resolves an icon name against common Linux icon-theme directories.
    /// @param iconName Absolute path or icon name from a desktop entry.
    /// @return Matching icon file path, or null when no file is found.
    private static string? FindLinuxIcon(string iconName)
    {
        if (File.Exists(iconName))
            return iconName;

        var name = Path.GetFileNameWithoutExtension(iconName);
        var roots = new[]
        {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "share", "icons", "hicolor"),
            "/usr/share/icons/hicolor",
            "/usr/share/icons/Adwaita",
            "/usr/share/pixmaps"
        };
        var extensions = new[] { ".png", ".svg", ".jpg", ".jpeg" };

        foreach (var root in roots.Where(Directory.Exists))
        {
            foreach (var extension in extensions)
            {
                try
                {
                    var match = Directory.EnumerateFiles(root, name + extension, SearchOption.AllDirectories).FirstOrDefault();
                    if (match != null)
                        return match;
                }
                catch (IOException)
                {
                    continue;
                }
                catch (UnauthorizedAccessException)
                {
                    continue;
                }
            }
        }

        return null;
    }

    /// @brief Rasterizes or decodes an image into the normalized PNG icon dimensions.
    /// @param stream Encoded image stream.
    /// @param isSvg Whether the stream contains SVG markup.
    /// @return Normalized PNG bytes, or null when the image cannot be decoded.
    private static byte[]? Normalize(Stream stream, bool isSvg)
    {
        if (isSvg)
            return NormalizeSvg(stream);

        using var bitmap = SKBitmap.Decode(stream);
        if (bitmap == null || bitmap.Width <= 0 || bitmap.Height <= 0)
            return null;

        using var output = new SKBitmap(IconSize, IconSize, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(output);
        canvas.Clear(SKColors.Transparent);
        DrawCentered(canvas, bitmap, bitmap.Width, bitmap.Height);
        return EncodePng(output);
    }

    /// @brief Rasterizes an SVG into a centered, transparent square PNG.
    /// @param stream Stream containing SVG markup.
    /// @return Normalized PNG bytes, or null when the SVG is invalid.
    private static byte[]? NormalizeSvg(Stream stream)
    {
        using var svg = new SKSvg();
        var picture = svg.Load(stream);
        if (picture == null)
            return null;

        var bounds = picture.CullRect;
        if (bounds.Width <= 0 || bounds.Height <= 0)
            return null;

        using var output = new SKBitmap(IconSize, IconSize, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(output);
        canvas.Clear(SKColors.Transparent);
        var scale = Math.Min(IconSize / bounds.Width, IconSize / bounds.Height);
        canvas.Translate((IconSize - bounds.Width * scale) / 2, (IconSize - bounds.Height * scale) / 2);
        canvas.Scale(scale);
        canvas.Translate(-bounds.Left, -bounds.Top);
        canvas.DrawPicture(picture);
        return EncodePng(output);
    }

    /// @brief Draws a bitmap centered and scaled to fit within the icon canvas.
    /// @param canvas Destination canvas.
    /// @param bitmap Source bitmap.
    /// @param width Source bitmap width.
    /// @param height Source bitmap height.
    private static void DrawCentered(SKCanvas canvas, SKBitmap bitmap, int width, int height)
    {
        var scale = Math.Min(IconSize / (float)width, IconSize / (float)height);
        var destWidth = width * scale;
        var destHeight = height * scale;
        var destination = new SKRect(
            (IconSize - destWidth) / 2,
            (IconSize - destHeight) / 2,
            (IconSize + destWidth) / 2,
            (IconSize + destHeight) / 2);
        canvas.DrawBitmap(bitmap, destination);
    }

    /// @brief Encodes a Skia bitmap as PNG bytes.
    /// @param bitmap Bitmap to encode.
    /// @return Encoded PNG bytes, or null if encoding fails.
    private static byte[]? EncodePng(SKBitmap bitmap)
    {
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        return data?.ToArray();
    }
}
