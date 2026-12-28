using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Avalonia;
using Avalonia.Media;
using Avalonia.Styling;

namespace SilverDashboard.Core;

/// @brief Represents an accent color option shown in settings.
public record AccentColorOption(string Name, string Hex);

/// @brief Immutable snapshot of user-configurable application settings.
public readonly struct SettingData
{
    /// @brief Initializes a settings snapshot.
    /// @param userName User display name.
    /// @param language Language code.
    /// @param theme Theme selection.
    /// @param accentColor Accent color identifier or hexadecimal value.
    /// @param coloredNotebookIcons Whether notebook icons use their accent colors.
    public SettingData(string userName, string language, string theme, string accentColor, bool coloredNotebookIcons)
    {
        UserName = userName;
        Language = language;
        Theme = theme;
        AccentColor = accentColor;
        ColoredNotebookIcons = coloredNotebookIcons;
    }

    public string UserName { get; init; }
    public string Language { get; init; }
    public string Theme { get; init; }
    public string AccentColor { get; init; }
    public bool ColoredNotebookIcons { get; init; }

    /// @brief Compares two snapshots using the setting-specific string comparison rules.
    public static bool operator ==(SettingData left, SettingData right)
    {
        return string.Equals(left.UserName, right.UserName, StringComparison.Ordinal) &&
               string.Equals(left.Language, right.Language, StringComparison.OrdinalIgnoreCase) &&
               string.Equals(left.Theme, right.Theme, StringComparison.OrdinalIgnoreCase) &&
               string.Equals(left.AccentColor, right.AccentColor, StringComparison.OrdinalIgnoreCase) &&
               left.ColoredNotebookIcons == right.ColoredNotebookIcons;
    }

    /// @brief Determines whether two snapshots differ.
    public static bool operator !=(SettingData left, SettingData right)
    {
        return !(left == right);
    }

    /// @brief Determines whether an object is an equal settings snapshot.
    public override bool Equals(object? obj) => obj is SettingData other && this == other;

    /// @brief Computes a hash code consistent with the snapshot equality rules.
    public override int GetHashCode()
    {
        return HashCode.Combine(
            UserName,
            StringComparer.OrdinalIgnoreCase.GetHashCode(Language),
            StringComparer.OrdinalIgnoreCase.GetHashCode(Theme),
            StringComparer.OrdinalIgnoreCase.GetHashCode(AccentColor),
            ColoredNotebookIcons);
    }
}

/// @brief Stores, loads, and applies persistent application settings.
/// @details Also exposes theme and accent resources and raises events when their values change.
public static class Setting
{
    public const string ThemeAccentOption = "Theme";
    public const string DefaultAccentColor = "#2563EB";

    public static readonly IReadOnlyList<AccentColorOption> AccentPalette = new List<AccentColorOption>
    {
        new("Emerald", "#059669"),
        new("Green", "#22C55E"),
        new("Teal", "#0D9488"),
        new("Cyan", "#0891B2"),
        new("Blue (Default)", "#2563EB"),
        new("Indigo", "#4F46E5"),
        new("Violet", "#7C3AED"),
        new("Purple", "#9333EA"),
        new("Pink", "#DB2777"),
        new("Rose", "#E11D48"),
        new("Orange", "#EA580C"),
        new("Amber", "#D97706")
    };

    public static readonly IReadOnlyList<string> NotebookIcons = new[]
    {
        "anchor", "camera", "controller", "folder", "gem", "heart", "house", "laptop", "mail", "note", "pencil"
    };

    public static string DocumentsRoot { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), AppInfo.AppName);

    public static string SettingsDir { get; } = Path.Combine(DocumentsRoot, "Settings");
    public static string LocalizationDir { get; } = Path.Combine(SettingsDir, "Localization");
    public static string DashboardsDir { get; } = Path.Combine(DocumentsRoot, "Dashboards");
    public static string NotebooksDir { get; } = Path.Combine(DashboardsDir, "notebooks");

    // Exact filename specified in prompt: confg.conf
    public static string ConfigFilePath { get; } = Path.Combine(SettingsDir, "confg.conf");

    public static string UserName { get; set; } = string.Empty;
    public static string Language { get; set; } = "en";
    public static string Theme { get; set; } = "System"; // System | Dark | Light
    public static string AccentColor { get; set; } = DefaultAccentColor;
    public static bool ColoredNotebookIcons { get; set; } = true;

    public static event EventHandler? ThemeChanged;
    public static event EventHandler? AccentColorChanged;
    public static event EventHandler? SettingsSaved;

    public static bool ConfigExists => File.Exists(ConfigFilePath);
    public static SettingData CurrentData => new(UserName, Language, Theme, AccentColor, ColoredNotebookIcons);

    /// @brief Applies every value from a settings snapshot and updates theme resources.
    /// @param data Settings snapshot to apply.
    public static void ApplyData(SettingData data)
    {
        UserName = data.UserName;
        Language = data.Language;
        Theme = data.Theme;
        AccentColor = data.AccentColor;
        ColoredNotebookIcons = data.ColoredNotebookIcons;
        ApplyTheme();
        ApplyAccentColor();
    }

    /// @brief Applies a snapshot only when it differs from the current settings.
    /// @param data Settings snapshot to compare and apply.
    /// @return True when the settings are current after the call.
    public static bool ApplyChangedData(SettingData data)
    {
        if (CurrentData == data)
            return true;

        ApplyData(data);
        return true;
    }

    /// @brief Creates the application settings, localization, dashboard, and notebook directories.
    /// @return True when all required directories exist; otherwise, false.
    public static bool EnsureDirectories()
    {
        try
        {
            Directory.CreateDirectory(DocumentsRoot);
            Directory.CreateDirectory(SettingsDir);
            Directory.CreateDirectory(LocalizationDir);
            Directory.CreateDirectory(DashboardsDir);
            Directory.CreateDirectory(NotebooksDir);
            return true;
        }
        catch (Exception ex)
        {
            ErrorHandler.ShowError("CONFIG_DIRECTORY_CREATE", ex.Message, "Setting.EnsureDirectories");
            return false;
        }
    }

    /// @brief Loads the configuration file and applies any recognized setting values.
    /// @return True when the file was read successfully; otherwise, false.
    public static bool TryLoadSetting()
    {
        if (!EnsureDirectories())
            return false;

        if (!File.Exists(ConfigFilePath))
            return false;

        try
        {
            using var reader = new StreamReader(ConfigFilePath, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
            while (reader.ReadLine() is { } rawLine)
            {
                var line = rawLine.Trim();
                if (string.IsNullOrEmpty(line) || line.StartsWith('#') || line.StartsWith("//"))
                    continue;

                var sep = line.IndexOf('=');
                if (sep <= 0)
                    continue;

                var key = line[..sep].Trim();
                var value = line[(sep + 1)..].Trim();

                switch (key.ToLowerInvariant())
                {
                    case "username":
                        UserName = value;
                        break;
                    case "language":
                        if (!string.IsNullOrWhiteSpace(value))
                            Language = value;
                        break;
                    case "theme":
                        if (value is "System" or "Dark" or "Light")
                            Theme = value;
                        break;
                    case "accentcolor":
                        if (IsThemeAccent(value) || Color.TryParse(value, out _))
                            AccentColor = value;
                        break;
                    case "colorednotebookicons":
                        if (bool.TryParse(value, out var coloredNotebookIcons))
                            ColoredNotebookIcons = coloredNotebookIcons;
                        break;
                }
            }

            return true;
        }
        catch (Exception ex)
        {
            ErrorHandler.ShowError("CONFIG_READ", ex.Message, ConfigFilePath);
            return false;
        }
    }

    /// @brief Saves the current settings to the configuration file.
    /// @return True when the settings were written successfully; otherwise, false.
    public static bool SaveSetting()
    {
        return SaveSetting(CurrentData);
    }

    /// @brief Saves a settings snapshot and applies it after a successful write.
    /// @param data Settings snapshot to persist.
    /// @return True when the settings were written successfully; otherwise, false.
    public static bool SaveSetting(SettingData data)
    {
        if (!EnsureDirectories())
            return false;

        try
        {
            var sb = new StringBuilder();
            sb.AppendLine("# SilverDashboard v" + AppInfo.AppVersion + " configuration");
            sb.AppendLine($"UserName={data.UserName}");
            sb.AppendLine($"Language={data.Language}");
            sb.AppendLine($"Theme={data.Theme}");
            sb.AppendLine($"AccentColor={data.AccentColor}");
            sb.AppendLine($"ColoredNotebookIcons={data.ColoredNotebookIcons}");

            using (var writer = new StreamWriter(ConfigFilePath, append: false, Encoding.UTF8))
                writer.Write(sb.ToString());
            ApplyChangedData(data);
            SettingsSaved?.Invoke(null, EventArgs.Empty);
            return true;
        }
        catch (Exception ex)
        {
            ErrorHandler.ShowError("CONFIG_WRITE", ex.Message, ConfigFilePath);
            return false;
        }
    }

    /// @brief Applies the selected theme variant to the current Avalonia application.
    public static void ApplyTheme()
    {
        if (Application.Current == null)
            return;

        Application.Current.RequestedThemeVariant = Theme switch
        {
            "Dark" => ThemeVariant.Dark,
            "Light" => ThemeVariant.Light,
            _ => ThemeVariant.Default
        };

        ThemeChanged?.Invoke(null, EventArgs.Empty);
    }

    /// @brief Applies the selected accent brush and notifies accent-color listeners.
    public static void ApplyAccentColor()
    {
        if (Application.Current != null && IsThemeAccent(AccentColor))
        {
            Application.Current.Resources["AccentBrush"] = GetThemeAccentBrush();
        }
        else if (Application.Current != null && Color.TryParse(AccentColor, out var color))
        {
            Application.Current.Resources["AccentBrush"] = new SolidColorBrush(color);
        }

        AccentColorChanged?.Invoke(null, EventArgs.Empty);
    }

    /// @brief Resolves the configured accent color to a brush with a default fallback.
    /// @return Brush for the current accent selection.
    public static IBrush GetAccentBrush()
    {
        if (IsThemeAccent(AccentColor))
            return GetThemeAccentBrush();

        if (Color.TryParse(AccentColor, out var color))
            return new SolidColorBrush(color);

        return new SolidColorBrush(Color.Parse(DefaultAccentColor));
    }

    /// @brief Gets a valid custom notebook color, or the default accent color.
    /// @return Hexadecimal notebook accent color.
    public static string GetNotebookAccentColor()
    {
        return !IsThemeAccent(AccentColor) && Color.TryParse(AccentColor, out _)
            ? AccentColor
            : DefaultAccentColor;
    }

    /// @brief Resolves the theme-provided accent brush for the active theme variant.
    /// @return Theme accent brush or a theme-appropriate fallback brush.
    public static IBrush GetThemeAccentBrush()
    {
        var theme = Theme switch
        {
            "Dark" => ThemeVariant.Dark,
            "Light" => ThemeVariant.Light,
            _ => ThemeVariant.Default
        };

        if (Application.Current?.TryGetResource("ThemeAccentBrush", theme, out var resource) == true)
        {
            if (resource is IBrush brush)
                return brush;
            if (resource is Color color)
                return new SolidColorBrush(color);
        }

        return new SolidColorBrush(string.Equals(Theme, "Light", StringComparison.OrdinalIgnoreCase)
            ? Color.Parse("#0F0F0F")
            : Color.Parse("#FCFCFC"));
    }

    /// @brief Determines whether a color value requests the theme-defined accent.
    /// @param value Accent selection to inspect.
    /// @return True when value matches the theme accent option.
    private static bool IsThemeAccent(string value) =>
        string.Equals(value, ThemeAccentOption, StringComparison.OrdinalIgnoreCase);
}
