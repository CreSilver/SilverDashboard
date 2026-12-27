using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security;

namespace AppLib.Notifications;

/// @brief Sends native operating system notifications across supported desktop platforms.
public static class NodificationHelper
{
    /// @brief Attempts to display an operating system notification.
    /// @param title Notification title.
    /// @param message Notification body text.
    /// @param appName Optional application name displayed by the platform.
    /// @return True when the platform notification command was successfully started; otherwise false.
    public static bool SendNotification(string title, string message, string? appName = null)
    {
        var safeTitle = title ?? string.Empty;
        var safeMessage = message ?? string.Empty;
        var safeAppName = string.IsNullOrWhiteSpace(appName) ? "App" : appName.Trim();

        try
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
                return SendLinuxNotification(safeTitle, safeMessage, safeAppName);

            if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
                return SendMacOsNotification(safeTitle, safeMessage);

            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                return SendWindowsNotification(safeTitle, safeMessage, safeAppName);

            return false;
        }
        catch
        {
            return false;
        }
    }

    /// @brief Sends a notification on Linux using notify-send.
    private static bool SendLinuxNotification(string title, string message, string appName)
    {
        var psi = new ProcessStartInfo
        {
            FileName = "notify-send",
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        psi.ArgumentList.Add("--app-name=" + appName);
        psi.ArgumentList.Add(title);
        psi.ArgumentList.Add(message);

        using var process = Process.Start(psi);
        return process != null;
    }

    /// @brief Sends a notification on macOS using osascript.
    private static bool SendMacOsNotification(string title, string message)
    {
        var escapedTitle = EscapeAppleScript(title);
        var escapedMessage = EscapeAppleScript(message);

        var psi = new ProcessStartInfo
        {
            FileName = "osascript",
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        psi.ArgumentList.Add("-e");
        psi.ArgumentList.Add($"display notification \"{escapedMessage}\" with title \"{escapedTitle}\"");

        using var process = Process.Start(psi);
        return process != null;
    }

    /// @brief Sends a toast notification on Windows through PowerShell and WinRT APIs.
    private static bool SendWindowsNotification(string title, string message, string appName)
    {
        var xmlTitle = EscapePowerShellSingleQuoted(SecurityElement.Escape(title) ?? string.Empty);
        var xmlMessage = EscapePowerShellSingleQuoted(SecurityElement.Escape(message) ?? string.Empty);
        var psAppName = EscapePowerShellSingleQuoted(appName);

        var script =
            "[Windows.UI.Notifications.ToastNotificationManager, Windows.UI.Notifications, ContentType = WindowsRuntime] > $null; " +
            "$template = [Windows.UI.Notifications.ToastNotificationManager]::GetTemplateContent([Windows.UI.Notifications.ToastTemplateType]::ToastText02); " +
            "$nodes = $template.GetElementsByTagName('text'); " +
            $"$nodes.Item(0).AppendChild($template.CreateTextNode('{xmlTitle}')) > $null; " +
            $"$nodes.Item(1).AppendChild($template.CreateTextNode('{xmlMessage}')) > $null; " +
            "$toast = [Windows.UI.Notifications.ToastNotification]::new($template); " +
            $"$notifier = [Windows.UI.Notifications.ToastNotificationManager]::CreateToastNotifier('{psAppName}'); " +
            "$notifier.Show($toast);";

        var psi = new ProcessStartInfo
        {
            FileName = "powershell",
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        psi.ArgumentList.Add("-NoProfile");
        psi.ArgumentList.Add("-NonInteractive");
        psi.ArgumentList.Add("-WindowStyle");
        psi.ArgumentList.Add("Hidden");
        psi.ArgumentList.Add("-Command");
        psi.ArgumentList.Add(script);

        using var process = Process.Start(psi);
        return process != null;
    }

    /// @brief Escapes backslashes and double quotes for AppleScript string literals.
    private static string EscapeAppleScript(string value) =>
        value.Replace("\\", "\\\\").Replace("\"", "\\\"");

    /// @brief Escapes single quotes for single-quoted PowerShell string literals.
    private static string EscapePowerShellSingleQuoted(string value) =>
        value.Replace("'", "''");
}
