using System;
using System.Collections.Generic;
using System.Linq;
using AppLib.Buttons;
using AppLib.Modals;
using AppLib.Switches;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using SilverDashboard.Core;
using SilverDashboard.Services;
using SilverDashboard.ViewModels;

namespace SilverDashboard.Views;

/// @brief Builds the settings workflow for profile, appearance, and configuration actions.
public static class SettingsModalContent
{
    /// @brief Creates a full-screen settings form with save, back, and restart actions.
    /// @param state Shared application state and localization.
    /// @param showSmallModal Callback used to display confirmation and notice dialogs.
    /// @param onNotice Callback used to display a saved-settings notice.
    /// @param onRestartConfiguration Callback that starts the configuration restart workflow.
    /// @return Configured settings modal.
    public static FullScreenModal Create(
        AppState state,
        Action<SmallModal> showSmallModal,
        Action<string> onNotice,
        Action onRestartConfiguration)
    {
        var initialData = Setting.CurrentData;
        var initialLang = initialData.Language;
        var nameInput = UiHelpers.CreateInput(state, state.T("onboarding_name_placeholder"), initialData.UserName);

        state.Localization.FindLanguages();
        var langCombo = new ComboBox
        {
            ItemsSource = state.Localization.Languages,
            SelectedItem = state.Localization.Languages.FirstOrDefault(language =>
                string.Equals(language, initialData.Language, StringComparison.OrdinalIgnoreCase)) ?? "en",
            MinWidth = 180
        };
        langCombo.Classes.Add("sd-combo");

        var themeSwitch = new ImageSwich()
            .AddOption("System", AppIconService.CreateImage("daynight_cycle", 16), "System")
            .AddOption("Dark", AppIconService.CreateImage("moon", 16), "Dark")
            .AddOption("Light", AppIconService.CreateImage("sun", 16), "Light");
        themeSwitch.SelectByValue(initialData.Theme);

        var selectedAccentHex = initialData.AccentColor;
        var coloredNotebookIconsCheck = new CheckBox
        {
            Content = state.T("settings_colored_notebook_icons"),
            IsChecked = initialData.ColoredNotebookIcons,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        var swatchPanel = UiHelpers.CreateAccentPalette(
            selectedAccentHex,
            hex => selectedAccentHex = hex,
            includeThemeOption: true,
            themeOptionLabel: state.T("settings_theme"));

        nameInput.Width = 280;
        nameInput.HorizontalAlignment = HorizontalAlignment.Center;
        nameInput.TextAlignment = TextAlignment.Center;
        langCombo.HorizontalAlignment = HorizontalAlignment.Center;
        themeSwitch.HorizontalAlignment = HorizontalAlignment.Center;

        /// @brief Creates a centered label with the requested typography.
        TextBlock CenteredLabel(string text, double size = 13, FontWeight weight = FontWeight.Normal, bool secondary = false)
        {
            var tb = UiHelpers.CreateText(text, size, weight, secondary);
            tb.HorizontalAlignment = HorizontalAlignment.Center;
            tb.TextAlignment = TextAlignment.Center;
            return tb;
        }

        var generalSection = UiHelpers.CreateBox(new StackPanel
        {
            Spacing = 12,
            HorizontalAlignment = HorizontalAlignment.Center,
            Children =
            {
                CenteredLabel(state.T("settings_general"), 16, FontWeight.SemiBold),
                new StackPanel
                {
                    Spacing = 4,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Children = { CenteredLabel(state.T("settings_user_name"), 13, FontWeight.Medium), nameInput }
                },
                new StackPanel
                {
                    Spacing = 4,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Children =
                    {
                        CenteredLabel(state.T("settings_language"), 13, FontWeight.Medium),
                        langCombo,
                        CenteredLabel(state.T("settings_language_restart_note"), 12, secondary: true)
                    }
                }
            }
        }, 18);

        var customizationSection = UiHelpers.CreateBox(new StackPanel
        {
            Spacing = 12,
            HorizontalAlignment = HorizontalAlignment.Center,
            Children =
            {
                CenteredLabel(state.T("settings_customization"), 16, FontWeight.SemiBold),
                new StackPanel
                {
                    Spacing = 4,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Children = { CenteredLabel(state.T("settings_theme"), 13, FontWeight.Medium), themeSwitch }
                },
                new StackPanel
                {
                    Spacing = 8,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Children =
                    {
                        CenteredLabel(state.T("settings_accent_color"), 13, FontWeight.Medium),
                        CenteredLabel(state.T("settings_accent_color_note"), 12, secondary: true),
                        swatchPanel
                    }
                },
                coloredNotebookIconsCheck
            }
        }, 18);

        FullScreenModal? modal = null;
        /// @brief Reads all controls into a candidate settings snapshot.
        SettingData BuildDraft()
        {
            return new SettingData(
                (nameInput.Text ?? string.Empty).Trim(),
                langCombo.SelectedItem as string ?? "en",
                themeSwitch.SelectedValue ?? "System",
                selectedAccentHex,
                coloredNotebookIconsCheck.IsChecked ?? true);
        }

        /// @brief Saves a candidate settings snapshot and reports language or save changes.
        /// @param closeModal Whether to close the settings modal after saving.
        /// @return True when the snapshot was saved successfully.
        bool SaveDraft(bool closeModal)
        {
            var draft = BuildDraft();
            if (!Setting.SaveSetting(draft))
                return false;

            if (closeModal)
                modal?.Close();

            if (!string.Equals(draft.Language, initialLang, StringComparison.OrdinalIgnoreCase))
            {
                showSmallModal(SmallModal.CreateInfo(
                    state.T("settings_restart_title"),
                    state.T("settings_restart_message"),
                    state.T("btn_ok")));
            }
            else
            {
                onNotice(state.T("settings_saved_notice"));
            }
            return true;
        }

        /// @brief Handles back navigation, prompting when settings differ from the initial snapshot.
        void RequestBack()
        {
            var draft = BuildDraft();
            if (draft == initialData)
            {
                modal?.Close();
                return;
            }

            showSmallModal(SmallModal.CreateConfirm(
                state.T("settings_unsaved_title"),
                state.T("settings_unsaved_message"),
                state.T("settings_save_changes"),
                state.T("settings_discard_changes"),
                () => SaveDraft(true),
                () => modal?.Close()));
        }

        var restartConfigurationBtn = new StandardButton(state.T("settings_restart_configuration"));
        restartConfigurationBtn.Click += (_, _) =>
        {
            var draft = BuildDraft();
            if (draft != initialData)
            {
                showSmallModal(SmallModal.CreateConfirm(
                    state.T("settings_unsaved_title"),
                    state.T("settings_unsaved_message"),
                    state.T("settings_save_changes"),
                    state.T("settings_discard_changes"),
                    () =>
                    {
                        if (SaveDraft(false))
                        {
                            modal?.Close();
                            onRestartConfiguration();
                        }
                    },
                    () =>
                    {
                        modal?.Close();
                        onRestartConfiguration();
                    }));
            }
            else
            {
                modal?.Close();
                onRestartConfiguration();
            }
        };

        var importDashBtn = new StandardButton(state.T("settings_import_dash"));
        importDashBtn.Click += async (_, _) =>
        {
            var topLevel = TopLevel.GetTopLevel(importDashBtn);
            var imported = await BackupService.ImportNotebookAsync(state, topLevel);
            if (imported != null)
            {
                modal?.Close();
                onNotice(string.Format(state.T("backup_import_success"), imported.Name));
            }
        };

        var configurationSection = UiHelpers.CreateBox(new StackPanel
        {
            Spacing = 10,
            HorizontalAlignment = HorizontalAlignment.Center,
            Children =
            {
                CenteredLabel(state.T("settings_configuration"), 16, FontWeight.SemiBold),
                importDashBtn,
                restartConfigurationBtn
            }
        }, 18);

        var body = new StackPanel
        {
            Spacing = 14,
            MaxWidth = 680,
            MinWidth = 420,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 8, 0, 24),
            Children = { generalSection, customizationSection, configurationSection }
        };

        var saveBtn = new AllowButton(state.T("btn_save"));
        saveBtn.SetIconControl(AppIconService.CreateImage("save", 16));
        saveBtn.Click += (_, _) =>
        {
            SaveDraft(true);
        };

        modal = new FullScreenModal(state.T("settings_title"), body, state.T("btn_back"), saveBtn);
        modal.SetBackIconControl(AppIconService.CreateImage("arrow_up", 16, 270));
        modal.SetBackAction(RequestBack);
        return modal;
    }
}
