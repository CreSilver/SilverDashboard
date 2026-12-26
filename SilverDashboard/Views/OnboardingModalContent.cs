using System;
using System.Collections.Generic;
using System.Linq;
using AppLib.Buttons;
using AppLib.Modals;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using SilverDashboard.Core;
using SilverDashboard.ViewModels;

namespace SilverDashboard.Views;

/// @brief Builds the first-run profile, language, and appearance workflow.
public static class OnboardingModalContent
{
    /// @brief Creates the onboarding modal and its profile and appearance pages.
    /// @param state Shared application state and localization.
    /// @param onCompleted Callback invoked after settings are saved.
    /// @param onNotice Callback used to show a follow-up notice.
    /// @return Configured onboarding modal.
    public static SmallModal Create(AppState state, Action onCompleted, Action<string> onNotice)
    {
        state.Localization.FindLanguages();

        var nameInput = UiHelpers.CreateInput(state, state.T("onboarding_name_placeholder"), Setting.UserName);
        var languageCombo = new ComboBox
        {
            ItemsSource = state.Localization.Languages,
            SelectedItem = state.Localization.Languages.FirstOrDefault(language =>
                string.Equals(language, Setting.Language, StringComparison.OrdinalIgnoreCase)) ?? "en",
            MinWidth = 180
        };
        languageCombo.Classes.Add("sd-combo");

        /// @brief Creates a centered label with the requested typography.
        TextBlock CenteredLabel(string text, double size = 13, FontWeight weight = FontWeight.Normal, bool secondary = false)
        {
            var label = UiHelpers.CreateText(text, size, weight, secondary);
            label.HorizontalAlignment = HorizontalAlignment.Center;
            label.TextAlignment = TextAlignment.Center;
            return label;
        }

        nameInput.Width = 280;
        nameInput.HorizontalAlignment = HorizontalAlignment.Center;
        nameInput.TextAlignment = TextAlignment.Center;
        languageCombo.HorizontalAlignment = HorizontalAlignment.Center;

        var profilePage = new StackPanel
        {
            Spacing = 10,
            Children =
            {
                UiHelpers.CreateText(state.T("onboarding_subtitle"), 13, secondary: true),
                CenteredLabel(state.T("onboarding_name_label"), 13, FontWeight.SemiBold),
                nameInput,
                CenteredLabel(state.T("settings_language"), 13, FontWeight.SemiBold),
                languageCombo,
                CenteredLabel(state.T("settings_language_restart_note"), 12, secondary: true)
            }
        };

        var themeCombo = new ComboBox
        {
            ItemsSource = new List<string> { "System", "Dark", "Light" },
            SelectedItem = Setting.Theme,
            MinWidth = 180,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        themeCombo.Classes.Add("sd-combo");
        themeCombo.SelectionChanged += (_, _) =>
        {
            if (themeCombo.SelectedItem is string selectedTheme)
            {
                Setting.Theme = selectedTheme;
                Setting.ApplyTheme();
            }
        };

        var selectedAccentHex = Setting.AccentColor;
        var coloredNotebookIconsCheck = new CheckBox
        {
            Content = state.T("settings_colored_notebook_icons"),
            IsChecked = Setting.ColoredNotebookIcons,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        var swatchPanel = UiHelpers.CreateAccentPalette(
            selectedAccentHex,
            hex =>
            {
                selectedAccentHex = hex;
                Setting.AccentColor = hex;
                Setting.ApplyAccentColor();
            },
            includeThemeOption: true,
            themeOptionLabel: state.T("settings_theme"));

        var appearancePage = new StackPanel
        {
            Spacing = 14,
            Children =
            {
                CenteredLabel(state.T("settings_accent_color"), 13, FontWeight.SemiBold),
                swatchPanel,
                coloredNotebookIconsCheck,
                CenteredLabel(state.T("settings_theme"), 13, FontWeight.SemiBold),
                themeCombo
            }
        };

        var bodyHost = new ContentControl { Content = profilePage };
        var backButton = new StandardButton(state.T("btn_back")) { IsVisible = false };
        var nextButton = new AllowButton(state.T("btn_next"));
        var finishButton = new AllowButton(state.T("onboarding_finish")) { IsVisible = false };
        SmallModal? modal = null;

        backButton.Click += (_, _) =>
        {
            bodyHost.Content = profilePage;
            backButton.IsVisible = false;
            nextButton.IsVisible = true;
            finishButton.IsVisible = false;
        };
        nextButton.Click += (_, _) =>
        {
            bodyHost.Content = appearancePage;
            backButton.IsVisible = true;
            nextButton.IsVisible = false;
            finishButton.IsVisible = true;
        };
        finishButton.Click += (_, _) =>
        {
            var newLanguage = languageCombo.SelectedItem as string ?? "en";
            var languageChanged = !string.Equals(newLanguage, Setting.Language, StringComparison.OrdinalIgnoreCase);

            Setting.UserName = (nameInput.Text ?? string.Empty).Trim();
            Setting.Language = newLanguage;
            Setting.Theme = themeCombo.SelectedItem as string ?? "System";
            Setting.AccentColor = selectedAccentHex;
            Setting.ColoredNotebookIcons = coloredNotebookIconsCheck.IsChecked ?? true;
            Setting.ApplyTheme();
            Setting.ApplyAccentColor();

            if (!Setting.SaveSetting())
                return;

            modal?.Close();
            onCompleted();
            if (languageChanged)
                onNotice(state.T("settings_restart_message"));
        };

        modal = new SmallModal(
            state.T("onboarding_title"),
            bodyHost,
            400,
            500,
            backButton,
            nextButton,
            finishButton)
        {
            CanCloseOnBackdrop = false
        };
        return modal;
    }
}
