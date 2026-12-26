using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;

namespace SilverDashboard;

/// @brief Loads application resources and initializes the desktop lifetime.
public partial class App : Application
{
    /// @brief Loads the Avalonia XAML resources for the application.
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    /// @brief Creates the main window after the desktop lifetime is initialized.
    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = new MainWindow();
        }

        base.OnFrameworkInitializationCompleted();
    }
}