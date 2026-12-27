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
    /// @param path Executable path, command name, or direct path to a .desktop file.
    /// @return Normalized PNG bytes, or null when no matching desktop icon is found.
    private static byte[]? LoadLinuxIcon(string path)
    {
        var expandedPath = ExpandHomePath(path.Trim());

        // 1. Direct .desktop file path: read its [Desktop Entry] Icon= directly
        if (expandedPath.EndsWith(".desktop", StringComparison.OrdinalIgnoreCase) && File.Exists(expandedPath))
        {
            var directIcon = ReadDesktopEntryIcon(expandedPath);
            if (!string.IsNullOrWhiteSpace(directIcon))
            {
                var directIconBytes = TryLoadLinuxIconByName(directIcon);
                if (directIconBytes != null)
                    return directIconBytes;
            }
            return null;
        }

        // 2. Otherwise search desktop entries whose Exec= matches the target executable/command name
        var executable = Path.GetFileNameWithoutExtension(expandedPath);
        if (string.IsNullOrWhiteSpace(executable))
            executable = Path.GetFileName(expandedPath);

        foreach (var desktopFile in GetDesktopFiles())
        {
            var execValue = ReadDesktopEntryField(desktopFile, "Exec");
            if (execValue == null || !ExecMatches(execValue, executable))
                continue;

            var iconName = ReadDesktopEntryField(desktopFile, "Icon");
            if (string.IsNullOrWhiteSpace(iconName))
                continue;

            var iconBytes = TryLoadLinuxIconByName(iconName);
            if (iconBytes != null)
                return iconBytes;
        }

        return null;
    }

    /// @brief Reads the Icon field from a .desktop file's [Desktop Entry] section.
    private static string? ReadDesktopEntryIcon(string desktopFile) =>
        ReadDesktopEntryField(desktopFile, "Icon");

    /// @brief Reads a field value from the [Desktop Entry] section of a .desktop file.
    private static string? ReadDesktopEntryField(string desktopFile, string fieldName)
    {
        string[] lines;
        try
        {
            lines = File.ReadAllLines(desktopFile);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }

        var inMainSection = false;
        var prefix = fieldName + "=";

        foreach (var rawLine in lines)
        {
            var line = rawLine.Trim();
            if (string.IsNullOrEmpty(line) || line.StartsWith('#'))
                continue;

            if (line.StartsWith('[') && line.EndsWith(']'))
            {
                inMainSection = string.Equals(line, "[Desktop Entry]", StringComparison.Ordinal);
                continue;
            }

            if (inMainSection && line.StartsWith(prefix, StringComparison.Ordinal))
            {
                var value = line[prefix.Length..].Trim();
                return string.IsNullOrEmpty(value) ? null : value;
            }
        }

        return null;
    }

    /// @brief Resolves a Linux icon name or path and normalizes it to PNG bytes.
    private static byte[]? TryLoadLinuxIconByName(string iconName)
    {
        var expanded = ExpandHomePath(iconName.Trim());
        var iconPath = FindLinuxIcon(expanded);
        if (iconPath == null)
            return null;

        try
        {
            using var stream = File.OpenRead(iconPath);
            return Normalize(stream, Path.GetExtension(iconPath).Equals(".svg", StringComparison.OrdinalIgnoreCase));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
    }

    /// @brief Expands a leading "~/" to the current user's home directory.
    private static string ExpandHomePath(string path)
    {
        if (path.StartsWith("~/", StringComparison.Ordinal))
        {
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (!string.IsNullOrEmpty(home))
                return Path.Combine(home, path[2..]);
        }
        return path;
    }

    /// @brief Enumerates standard per-user and system directories for desktop entries.
    /// @return Paths of discovered .desktop files.
    private static string[] GetDesktopFiles()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var roots = new[]
        {
            Path.Combine(home, ".local", "share", "applications"),
            Path.Combine(home, ".local", "share", "flatpak", "exports", "share", "applications"),
            "/var/lib/flatpak/exports/share/applications",
            "/var/lib/snapd/desktop/applications",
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

        // Only strip known image extensions so reverse-DNS names like "org.gnome.Calculator" stay intact
        var extensions = new[] { ".png", ".svg", ".jpg", ".jpeg" };
        var existingExt = Path.GetExtension(iconName);
        var name = extensions.Contains(existingExt, StringComparer.OrdinalIgnoreCase)
            ? Path.GetFileNameWithoutExtension(iconName)
            : iconName;

        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var roots = new[]
        {
            Path.Combine(home, ".local", "share", "icons", "hicolor"),
            Path.Combine(home, ".local", "share", "icons"),
            Path.Combine(home, ".icons"),
            Path.Combine(home, ".local", "share", "flatpak", "exports", "share", "icons"),
            "/var/lib/flatpak/exports/share/icons",
            "/var/lib/snapd/desktop/icons",
            "/usr/share/icons/hicolor",
            "/usr/share/icons/Adwaita",
            "/usr/share/icons",
            "/usr/share/pixmaps"
        };

        foreach (var root in roots.Distinct(StringComparer.Ordinal).Where(Directory.Exists))
        {
            foreach (var extension in extensions)
            {
                var match = EnumerateFilesSafely(root, name + extension).FirstOrDefault();
                if (match != null)
                    return match;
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
