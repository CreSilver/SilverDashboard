using Avalonia;
using System;

namespace SilverDashboard;

/// @brief Configures and starts the SilverDashboard desktop application.
class Program
{
    // Initialization code. Don't use any Avalonia, third-party APIs or any
    // SynchronizationContext-reliant code before AppMain is called: things aren't initialized
    // yet and stuff might break.
    [STAThread]
    /// @brief Starts Avalonia using the classic desktop application lifetime.
    /// @param args Command-line arguments forwarded to the desktop lifetime.
    public static void Main(string[] args) => BuildAvaloniaApp()
        .StartWithClassicDesktopLifetime(args);

    // Avalonia configuration, don't remove; also used by visual designer.
    /// @brief Creates the configured Avalonia application builder.
    /// @return Builder configured with platform detection, Wayland, fonts, and tracing.
    public static AppBuilder BuildAvaloniaApp()
    {
        var builder = AppBuilder.Configure<App>()
            .UsePlatformDetect();

        if (OperatingSystem.IsLinux() &&
            !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WAYLAND_DISPLAY")))
        {
            builder = builder.UseWayland();
        }

        return builder
            .WithInterFont()
            .LogToTrace();
    }
}