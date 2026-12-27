using System;
using System.Diagnostics;

namespace SilverDashboard.Core;

/// @brief Maps application error codes to localized messages and displays alerts.
public static class ErrorHandler
{
    public static AppLib.Localization.Localization? Localization { get; set; }

    /// @brief Resolves an error code to its localized message key.
    /// @param code Application error identifier.
    /// @return Localized error text when localization is available, otherwise the mapped key.
    public static string GetErrorMessage(string code)
    {
        var locKey = code switch
        {
            "CONFIG_LOAD" => "err_config_load",
            "CONFIG_SAVE" => "err_config_save",
            "CONFIG_DIRECTORY_CREATE" => "err_config_directory_create",
            "CONFIG_READ" => "err_config_read",
            "CONFIG_WRITE" => "err_config_write",
            "DATA_LOAD" => "err_data_load",
            "DATA_SAVE" => "err_data_save",
            "LAUNCH_APP" => "err_launch_app",
            "EMPTY_NAME" => "err_empty_name",
            "EMPTY_PATH" => "err_empty_path",
            "PIN_LIMIT" => "err_pin_limit",
            "MUSIC_PIN_LIMIT" => "err_music_pin_limit",
            "ICON_LOAD" => "err_icon_load",
            "ICON_PICKER" => "err_icon_picker",
            "MEMORY_LEAK" => "err_memory_leak",
            "NOTEBOOK_EMPTY_NAME" => "err_notebook_empty_name",
            "AUDIO_LOAD" => "err_audio_load",
            "AUDIO_PLAYBACK" => "err_audio_playback",
            _ => "err_unknown"
        };

        if (Localization != null)
            return Localization.GetPhrase(locKey);

        return locKey;
    }

    public static Action<string, string>? ShowAlertCallback { get; set; }

    /// @brief Logs an error and forwards its formatted message to the configured alert callback.
    /// @param code Application error identifier.
    /// @param details Optional diagnostic details appended to the message.
    /// @param location Optional location appended to the message.
    public static void ShowError(string code, string? details = null, string? location = null)
    {
        var title = Localization?.GetPhrase("error_title") ?? "Error";
        var message = GetErrorMessage(code);
        if (!string.IsNullOrWhiteSpace(details))
            message = $"{message}\n{details}";
        if (!string.IsNullOrWhiteSpace(location))
            message = $"{message}\nLocation: {location}";

        Trace.TraceError("{0}: {1}", title, message);
        ShowAlertCallback?.Invoke(title, message);
    }
}
