using System;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace SilverDashboard.Core;

/// @brief Provides application identity constants and the lazily loaded application icon.
public static class AppInfo
{
    public const string AppName = "SilverDashboard";
    public const string AppVersion = "2.0 dev7.2";
    public const string AppIconUri = "avares://SilverDashboard/Assets/logo.png";

    private static Bitmap? _cachedIcon;

    public static Bitmap? AppIcon
    {
        get
        {
            if (_cachedIcon != null)
                return _cachedIcon;

            try
            {
                using var stream = AssetLoader.Open(new Uri(AppIconUri));
                _cachedIcon = new Bitmap(stream);
            }
            catch
            {
                _cachedIcon = null;
            }

            return _cachedIcon;
        }
    }
}
