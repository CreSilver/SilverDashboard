using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace AppLib.Localization;

/// @brief Loads phrase translations and serves localized text with English fallbacks.
/// @details Language files use the UTF-8 .lang format described by the generated translation guide.
public class Localization
{
    public const string DefaultLanguage = "en";
    public const string GuideFileName = "_HOW_TO_TRANSLATE.txt";

    private static readonly Dictionary<string, string> FallbackEnglish = new(StringComparer.OrdinalIgnoreCase)
    {
        // General
        ["app_name"] = "SilverDashboard",
        ["btn_save"] = "Save",
        ["btn_cancel"] = "Cancel",
        ["btn_back"] = "Back",
        ["btn_allow"] = "Confirm",
        ["btn_close"] = "Close",
        ["btn_add"] = "Add",
        ["btn_edit"] = "Edit",
        ["btn_delete"] = "Delete",
        ["btn_ok"] = "OK",
        ["btn_start"] = "Start",
        ["btn_pause"] = "Pause",
        ["btn_reset"] = "Reset",
        ["btn_run"] = "Launch",
        ["btn_browse"] = "Browse",
        ["btn_next"] = "Next",

        // Sidebar
        ["sidebar_launch_dash"] = "Dashboard",
        ["sidebar_quick_runner"] = "Quick Runner",
        ["sidebar_todo_dash"] = "To-Do List",
        ["sidebar_add_notebook"] = "New Notebook",
        ["sidebar_settings"] = "Settings",
        ["sidebar_collapse"] = "Collapse Sidebar",
        ["sidebar_expand"] = "Expand Sidebar",
        ["sidebar_notebooks"] = "Notebooks",
        ["sidebar_notebook_options"] = "Notebook options",

        // Onboarding
        ["onboarding_title"] = "Welcome to SilverDashboard",
        ["onboarding_subtitle"] = "Let's set up your workspace in a few seconds.",
        ["onboarding_name_label"] = "Your Name",
        ["onboarding_name_placeholder"] = "Enter your name...",
        ["onboarding_finish"] = "Get Started",

        // Settings
        ["settings_title"] = "Settings",
        ["settings_general"] = "General",
        ["settings_customization"] = "Customization",
        ["settings_user_name"] = "User Name",
        ["settings_language"] = "Language",
        ["settings_language_restart_note"] = "Changing the language requires restarting the application.",
        ["settings_theme"] = "Theme",
        ["settings_theme_system"] = "System",
        ["settings_theme_dark"] = "Dark",
        ["settings_theme_light"] = "Light",
        ["settings_accent_color"] = "Accent Color",
        ["settings_accent_color_note"] = "Highlights the borders of the first three dashboards.",
        ["settings_colored_notebook_icons"] = "Use colorful icons for notebooks",
        ["settings_configuration"] = "Configuration",
        ["settings_import_dash"] = "Import Dash (.bacnote)",
        ["settings_restart_configuration"] = "Restart Configuration",
        ["settings_saved_notice"] = "Settings saved.",
        ["settings_restart_title"] = "Restart Required",
        ["settings_restart_message"] = "Language preference has been saved. Please restart SilverDashboard to apply the new language.",
        ["settings_unsaved_title"] = "Unsaved Settings",
        ["settings_unsaved_message"] = "Your settings have changed. Save or discard these changes?",
        ["settings_save_changes"] = "Save",
        ["settings_discard_changes"] = "Discard",

        // LaunchDash
        ["welcome_title"] = "Welcome back, {0}",
        ["welcome_title_anonymous"] = "Welcome back",
        ["todo_overview_title"] = "To-Do Overview",
        ["todo_empty"] = "You have no tasks.",
        ["stopwatch_title"] = "Stopwatch",
        ["timer_title"] = "Timer",
        ["timer_increase_hours"] = "Increase hours",
        ["timer_decrease_hours"] = "Decrease hours",
        ["timer_increase_minutes"] = "Increase minutes",
        ["timer_decrease_minutes"] = "Decrease minutes",
        ["timer_increase_seconds"] = "Increase seconds",
        ["timer_decrease_seconds"] = "Decrease seconds",
        ["timer_done_title"] = "Timer Finished",
        ["timer_done_message"] = "Your countdown timer has finished.",
        ["quick_access_title"] = "Quick Access",
        ["quick_access_empty"] = "Select up to 8 apps in Quick Runner.",
        ["quick_apps_title"] = "Quick Apps",

        // QuickRunner
        ["quickrunner_title"] = "Quick Runner",
        ["quickrunner_pinned_title"] = "Pinned Apps",
        ["quickrunner_pinned_hint"] = "Choose up to 8 apps to show in Quick Apps on the main dashboard.",
        ["quickrunner_slot_empty"] = "Empty Slot",
        ["quickrunner_all_title"] = "All Applications",
        ["quickrunner_add_title"] = "Add Application",
        ["quickrunner_add_music"] = "Add Music",
        ["quickrunner_all_music"] = "All Music",
        ["quickrunner_music_none_pinned"] = "No music is pinned.",
        ["quickrunner_music_library_empty"] = "No music has been added yet.",
        ["quickrunner_pinned_music_title"] = "Pinned Music",
        ["quickrunner_music_none_found"] = "No music was found.",
        ["quickrunner_music_picker_hint"] = "Choose an audio file or a folder containing audio.",
        ["quickrunner_music_choose_file"] = "Choose Music Files",
        ["quickrunner_music_choose_folder"] = "Choose Music Folder",
        ["quickrunner_music_options"] = "Music source options",
        ["quickrunner_music_edit_title"] = "Edit Music Source",
        ["quickrunner_music_delete_title"] = "Delete Music Source",
        ["quickrunner_music_delete_message"] = "Are you sure you want to remove '{0}' from the music library?",
        ["music_widget_title"] = "Music Player",
        ["music_shuffle"] = "Shuffle",
        ["music_sequential"] = "Play in order",
        ["quickrunner_app_settings"] = "Application Settings",
        ["quickrunner_app_options"] = "Application options",
        ["quickrunner_app_name"] = "Name",
        ["quickrunner_app_name_placeholder"] = "e.g. Terminal",
        ["quickrunner_app_path"] = "Executable / Command",
        ["quickrunner_app_path_placeholder"] = "e.g. code or /usr/bin/app",
        ["quickrunner_app_args"] = "Arguments (optional)",
        ["quickrunner_app_icon"] = "Custom icon (optional)",
        ["quickrunner_icon_default"] = "Use target application's icon",
        ["quickrunner_icon_current"] = "Current custom icon",
        ["quickrunner_icon_browse"] = "Choose Icon",
        ["quickrunner_icon_clear"] = "Clear",
        ["quickrunner_pin"] = "Pin",
        ["quickrunner_unpin"] = "Unpin",
        ["quickrunner_empty"] = "No applications added yet.",
        ["quickrunner_delete_confirm_title"] = "Delete Application",
        ["quickrunner_delete_confirm_msg"] = "Are you sure you want to remove '{0}'?",

        // TodoDash
        ["tododash_title"] = "To-Do List",
        ["todo_main_title"] = "Pinned Tasks",
        ["todo_secondary_title"] = "Other Tasks",
        ["todo_add_placeholder"] = "Add a new task...",
        ["todo_move_to_main"] = "Pin task",
        ["todo_move_to_secondary"] = "Unpin task",
        ["todo_confirm_delete"] = "Confirm deletion",
        ["todo_task_options"] = "Task options",
        ["todo_edit_modal_title"] = "Edit Task",
        ["todo_edit_placeholder"] = "Enter task title...",
        ["todo_empty_secondary"] = "No other tasks.",
        ["todo_delete_confirm_title"] = "Delete Task",
        ["todo_delete_confirm_msg"] = "Are you sure you want to delete this task?",

        // Notebook
        ["notebook_modal_create_title"] = "Create Notebook",
        ["notebook_modal_edit_title"] = "Edit Notebook",
        ["notebook_name_label"] = "Notebook Name",
        ["notebook_name_placeholder"] = "e.g. Work Notes",
        ["notebook_color_label"] = "Border Color",
        ["notebook_icon_label"] = "Icon",
        ["notebook_add_text"] = "Text Block",
        ["notebook_add_table"] = "Table",
        ["notebook_add_progress"] = "Progress",
        ["notebook_add_widget"] = "Add Widget",
        ["notebook_progress_edit_title"] = "Edit Progress Widget",
        ["notebook_progress_input_mode"] = "Value update method",
        ["notebook_progress_set_value"] = "Set value",
        ["notebook_progress_add_points"] = "Add points",
        ["notebook_progress_item_one"] = "Progress 1",
        ["notebook_progress_item_two"] = "Progress 2",
        ["notebook_progress_second"] = "Show a second progress bar",
        ["notebook_progress_label"] = "Label",
        ["notebook_progress_label_placeholder"] = "Optional label",
        ["notebook_progress_display_type"] = "Display type",
        ["notebook_progress_display_bar"] = "Bar",
        ["notebook_progress_display_circle"] = "Circle",
        ["notebook_progress_maximum"] = "Maximum value",
        ["notebook_progress_set_action"] = "Set",
        ["notebook_progress_add_action"] = "Add",
        ["notebook_add_graph"] = "Graph",
        ["notebook_graph_edit_title"] = "Edit Graph",
        ["notebook_graph_title"] = "Title",
        ["notebook_graph_title_placeholder"] = "Optional graph title",
        ["notebook_graph_type"] = "Graph type",
        ["notebook_graph_type_scatter"] = "XY Scatter",
        ["notebook_graph_type_bar"] = "Bar",
        ["notebook_graph_type_pie"] = "Pie",
        ["notebook_graph_min_value"] = "Start (minimum value)",
        ["notebook_graph_values"] = "Values",
        ["notebook_graph_label_placeholder"] = "Label",
        ["notebook_graph_value"] = "Value",
        ["notebook_graph_add_point"] = "Add Value",
        ["notebook_graph_remove_point"] = "Remove value",
        ["notebook_graph_empty"] = "No data yet. Click Edit to configure the graph.",
        ["notebook_finish_editing"] = "Finish Editing",
        ["notebook_add_row"] = "+ Row",
        ["notebook_remove_row"] = "- Row",
        ["notebook_add_col"] = "+ Column",
        ["notebook_remove_col"] = "- Column",
        ["notebook_merge_cells"] = "Merge Cells",
        ["notebook_unmerge_cells"] = "Unmerge Cells",
        ["notebook_merge_cells_hint"] = "Select a cell, then Shift-click another cell to select a range.",
        ["notebook_highlight_cells"] = "Highlight",
        ["notebook_cell_background"] = "Cell background",
        ["notebook_align_left"] = "Align left",
        ["notebook_align_center"] = "Align center",
        ["notebook_align_right"] = "Align right",
        ["notebook_bold"] = "Bold",
        ["notebook_italic"] = "Italic",
        ["notebook_color_red"] = "Light red",
        ["notebook_color_orange"] = "Light orange",
        ["notebook_color_yellow"] = "Light yellow",
        ["notebook_color_green"] = "Light green",
        ["notebook_color_cyan"] = "Light cyan",
        ["notebook_color_blue"] = "Light blue",
        ["notebook_color_purple"] = "Light purple",
        ["notebook_color_pink"] = "Light pink",
        ["notebook_color_gray"] = "Light gray",
        ["notebook_color_reset"] = "Remove background color",
        ["notebook_delete_block"] = "Remove Block",
        ["notebook_empty"] = "This notebook is empty. Add a text block or table above.",
        ["notebook_text_placeholder"] = "Write your notes here...",
        ["notebook_delete_confirm_title"] = "Delete Notebook",
        ["notebook_delete_confirm_msg"] = "Are you sure you want to permanently delete notebook '{0}'?",

        // Context Menu
        ["ctx_cut"] = "Cut",
        ["ctx_copy"] = "Copy",
        ["ctx_paste"] = "Paste",
        ["ctx_select_all"] = "Select All",
        ["ctx_edit_notebook"] = "Edit Notebook",
        ["ctx_duplicate_notebook"] = "Duplicate Notebook",
        ["ctx_export_notebook"] = "Export Notebook",
        ["backup_export_title"] = "Export Notebook",
        ["backup_import_title"] = "Import Dash",
        ["backup_export_success"] = "Notebook '{0}' was exported successfully.",
        ["backup_import_success"] = "Dash '{0}' was imported successfully.",
        ["err_backup_invalid"] = "The selected backup file is invalid or corrupted.",
        ["notebook_copy_suffix"] = "{0} (Copy)",
        ["ctx_move_up"] = "Move Up",
        ["ctx_move_down"] = "Move Down",
        ["ctx_delete_notebook"] = "Delete Notebook",
        ["todo_open_full"] = "Open To-Do",
        ["quickrunner_open_full"] = "Manage Runner",

        // Errors
        ["error_title"] = "Error",
        ["err_unknown"] = "An unexpected error occurred.",
        ["err_config_load"] = "Failed to load configuration file.",
        ["err_config_save"] = "Failed to save configuration file.",
        ["err_config_directory_create"] = "Failed to create application configuration directories.",
        ["err_config_read"] = "Failed to read application configuration.",
        ["err_config_write"] = "Failed to write application configuration.",
        ["err_data_load"] = "Failed to load dashboard data.",
        ["err_data_save"] = "Failed to save dashboard data.",
        ["err_launch_app"] = "Failed to launch application.",
        ["err_empty_name"] = "Name cannot be empty.",
        ["err_empty_path"] = "Executable path or command cannot be empty.",
        ["err_pin_limit"] = "You can pin at most 8 applications to the main dashboard.",
        ["err_music_pin_limit"] = "Only one music source can be pinned at a time.",
        ["err_icon_load"] = "Unable to load the application icon. Using the default icon.",
        ["err_icon_picker"] = "Unable to open the icon file picker.",
        ["err_memory_leak"] = "A tracked object was not shut down correctly or is still reachable.",
        ["err_notebook_empty_name"] = "Notebook name cannot be empty.",
        ["err_audio_load"] = "Failed to load the audio file.",
        ["err_audio_playback"] = "Audio playback failed."
    };

    private readonly string _localizationDirectory;
    private readonly Dictionary<string, string> _activePhrases = new(StringComparer.OrdinalIgnoreCase);

    public string CurrentLanguage { get; private set; } = DefaultLanguage;
    public List<string> Languages { get; private set; } = new() { DefaultLanguage };

    /// @brief Initializes localization data from a directory and selects the default language.
    /// @param localizationDirectory Directory containing language files.
    public Localization(string localizationDirectory)
    {
        _localizationDirectory = localizationDirectory;
        EnsureGuideFile();
        FindLanguages();
        SetLanguage(DefaultLanguage);
    }

    /// @brief Creates the translation guide when it is absent.
    /// @details The guide lists fallback phrases and explains the language-file format.
    public void EnsureGuideFile()
    {
        try
        {
            Directory.CreateDirectory(_localizationDirectory);
            var guidePath = Path.Combine(_localizationDirectory, GuideFileName);
            if (File.Exists(guidePath))
                return;

            var sb = new StringBuilder();
            sb.AppendLine("============================================================");
            sb.AppendLine("  SilverDashboard - Custom Localization File Guide");
            sb.AppendLine("============================================================");
            sb.AppendLine();
            sb.AppendLine("HOW TO CREATE A NEW LANGUAGE:");
            sb.AppendLine("1. Create a new UTF-8 text file in this folder.");
            sb.AppendLine("2. Name it using a language code and the .lang extension.");
            sb.AppendLine("   Examples: cs.lang, de.lang, sk.lang, fr.lang");
            sb.AppendLine("3. Put one translation per line in this exact format:");
            sb.AppendLine("   phrase_code = Translated text");
            sb.AppendLine();
            sb.AppendLine("RULES:");
            sb.AppendLine("- Lines starting with # or // are ignored (comments).");
            sb.AppendLine("- Empty lines are ignored.");
            sb.AppendLine("- Any missing phrase automatically falls back to English.");
            sb.AppendLine("- Placeholders like {0} must be kept if present in English.");
            sb.AppendLine("- Changing the language in Settings requires an app restart.");
            sb.AppendLine("- Files starting with '_' (like this guide) are ignored.");
            sb.AppendLine();
            sb.AppendLine("EXAMPLE (copy into e.g. cs.lang and translate values):");
            sb.AppendLine("------------------------------------------------------------");
            foreach (var kv in FallbackEnglish.OrderBy(k => k.Key, StringComparer.OrdinalIgnoreCase))
            {
                sb.AppendLine($"{kv.Key} = {kv.Value}");
            }

            File.WriteAllText(guidePath, sb.ToString(), Encoding.UTF8);
        }
        catch
        {
            // Keep app running even if guide cannot be written.
        }
    }

    /// @brief Scans the localization directory and refreshes the available language list.
    public void FindLanguages()
    {
        var found = new List<string> { DefaultLanguage };

        try
        {
            if (Directory.Exists(_localizationDirectory))
            {
                var files = Directory.GetFiles(_localizationDirectory, "*.lang");
                foreach (var file in files)
                {
                    var name = Path.GetFileNameWithoutExtension(file);
                    if (string.IsNullOrWhiteSpace(name) || name.StartsWith('_'))
                        continue;

                    if (!found.Contains(name, StringComparer.OrdinalIgnoreCase))
                        found.Add(name);
                }
            }
        }
        catch
        {
            // Ignore directory errors and keep English fallback.
        }

        Languages = found;
    }

    /// @brief Loads translations for a language, retaining English fallback behavior.
    /// @param language Language code matching a .lang file, or null/blank to select English.
    public void SetLanguage(string language)
    {
        _activePhrases.Clear();

        var normalized = string.IsNullOrWhiteSpace(language) ? DefaultLanguage : language.Trim();
        CurrentLanguage = DefaultLanguage;

        if (string.Equals(normalized, DefaultLanguage, StringComparison.OrdinalIgnoreCase))
            return;

        var path = Path.Combine(_localizationDirectory, $"{normalized}.lang");
        if (!File.Exists(path))
            return;

        try
        {
            foreach (var rawLine in File.ReadAllLines(path, Encoding.UTF8))
            {
                var line = rawLine.Trim();
                if (string.IsNullOrEmpty(line) || line.StartsWith('#') || line.StartsWith("//"))
                    continue;

                var sepIndex = line.IndexOf('=');
                if (sepIndex <= 0)
                    continue;

                var key = line[..sepIndex].Trim();
                var value = line[(sepIndex + 1)..].Trim();
                if (!string.IsNullOrEmpty(key))
                {
                    _activePhrases[key] = value.Replace("\\n", Environment.NewLine);
                }
            }

            CurrentLanguage = normalized;
        }
        catch
        {
            _activePhrases.Clear();
            CurrentLanguage = DefaultLanguage;
        }
    }

    /// @brief Retrieves a translated phrase, then an English fallback, then the original code.
    /// @param code Phrase key to resolve.
    /// @return Resolved phrase text, or an empty string when the key is blank.
    public string GetPhrase(string code)
    {
        if (string.IsNullOrWhiteSpace(code))
            return string.Empty;

        if (_activePhrases.TryGetValue(code, out var localized))
            return localized;

        if (FallbackEnglish.TryGetValue(code, out var english))
            return english;

        return code;
    }
}
