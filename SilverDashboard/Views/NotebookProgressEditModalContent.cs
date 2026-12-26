using System;
using System.Collections.Generic;
using AppLib.Buttons;
using AppLib.Modals;
using Avalonia.Controls;
using Avalonia.Layout;
using SilverDashboard.Core;
using SilverDashboard.Models;
using SilverDashboard.ViewModels;

namespace SilverDashboard.Views;

/// @brief Builds the editor for notebook progress items and their input mode.
public static class NotebookProgressEditModalContent
{
    /// @brief Holds one progress item's controls and converts them into its model value.
    private sealed record ProgressItemEditor(
        TextBox Label,
        ComboBox DisplayType,
        NumericUpDown Maximum,
        int CurrentValue)
    {
        /// @brief Reads and clamps the editor values into a progress item.
        /// @return Progress item represented by the current controls.
        public NotebookProgressItem Read()
        {
            var maximum = (int)Math.Clamp(
                Maximum.Value ?? 100,
                Maximum.Minimum,
                Maximum.Maximum);
            return new NotebookProgressItem
            {
                Label = Label.Text?.Trim() ?? string.Empty,
                DisplayType = DisplayType.SelectedIndex == 1
                    ? NotebookProgressDisplayType.Circle
                    : NotebookProgressDisplayType.Bar,
                Maximum = maximum,
                Value = Math.Clamp(CurrentValue, 0, maximum)
            };
        }
    }

    /// @brief Creates an editor for one or two progress indicators.
    /// @param state Shared localization and application state.
    /// @param block Notebook progress block being edited.
    /// @param onSaved Callback receiving the edited items and update mode.
    /// @return Configured progress-edit modal.
    public static SmallModal Create(
        AppState state,
        NotebookBlock block,
        Action<List<NotebookProgressItem>, NotebookProgressInputMode> onSaved)
    {
        var currentItems = block.ProgressItems ?? new List<NotebookProgressItem>();
        var first = currentItems.Count > 0
            ? currentItems[0]
            : new NotebookProgressItem();
        var second = currentItems.Count > 1
            ? currentItems[1]
            : new NotebookProgressItem();

        var modeInput = new ComboBox
        {
            ItemsSource = new[]
            {
                state.T("notebook_progress_set_value"),
                state.T("notebook_progress_add_points")
            },
            SelectedIndex = block.ProgressInputMode == NotebookProgressInputMode.AddPoints ? 1 : 0
        };
        var firstEditor = CreateItemEditor(state, first);
        var secondEditor = CreateItemEditor(state, second);
        var secondEnabled = new CheckBox
        {
            Content = state.T("notebook_progress_second"),
            IsChecked = currentItems.Count > 1
        };
        var secondPanel = CreateItemPanel(
            state,
            "notebook_progress_item_two",
            secondEditor);
        secondPanel.IsVisible = secondEnabled.IsChecked == true;
        secondEnabled.IsCheckedChanged += (_, _) =>
            secondPanel.IsVisible = secondEnabled.IsChecked == true;

        var body = new StackPanel
        {
            Spacing = 12,
            Children =
            {
                new StackPanel
                {
                    Spacing = 4,
                    Children =
                    {
                        UiHelpers.CreateText(state.T("notebook_progress_input_mode"), 13, Avalonia.Media.FontWeight.SemiBold),
                        modeInput
                    }
                },
                CreateItemPanel(state, "notebook_progress_item_one", firstEditor),
                secondEnabled,
                secondPanel
            }
        };
        var bodyScroll = new ScrollViewer
        {
            Content = body,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
            AllowAutoHide = false,
            MaxHeight = 440
        };

        SmallModal? modal = null;
        var cancelButton = new CancelButton(state.T("btn_cancel"));
        cancelButton.Click += (_, _) => modal?.Close();

        var saveButton = new AllowButton(state.T("btn_save"));
        saveButton.Click += (_, _) =>
        {
            var items = new List<NotebookProgressItem> { firstEditor.Read() };
            if (secondEnabled.IsChecked == true)
                items.Add(secondEditor.Read());

            onSaved(
                items,
                modeInput.SelectedIndex == 1
                    ? NotebookProgressInputMode.AddPoints
                    : NotebookProgressInputMode.SetValue);
            modal?.Close();
        };

        modal = new SmallModal(
            state.T("notebook_progress_edit_title"),
            bodyScroll,
            380,
            520,
            cancelButton,
            saveButton);
        return modal;
    }

    /// @brief Creates label, display-type, and maximum-value controls for one progress item.
    /// @param state Shared localization and application state.
    /// @param item Initial progress item values.
    /// @return Editor containing controls initialized from item.
    private static ProgressItemEditor CreateItemEditor(
        AppState state,
        NotebookProgressItem item)
    {
        var label = UiHelpers.CreateInput(
            state,
            state.T("notebook_progress_label_placeholder"),
            item.Label);
        var displayType = new ComboBox
        {
            ItemsSource = new[]
            {
                state.T("notebook_progress_display_bar"),
                state.T("notebook_progress_display_circle")
            },
            SelectedIndex = item.DisplayType == NotebookProgressDisplayType.Circle ? 1 : 0
        };
        var maximum = new NumericUpDown
        {
            Minimum = 1,
            Maximum = 1_000_000,
            Increment = 10,
            Value = Math.Clamp(item.Maximum, 1, 1_000_000),
            FormatString = "0"
        };
        return new ProgressItemEditor(label, displayType, maximum, item.Value);
    }

    /// @brief Arranges one progress editor into a labeled panel.
    /// @param state Shared localization and application state.
    /// @param titleKey Localization key for the panel title.
    /// @param editor Progress editor controls to display.
    /// @return Panel containing the editor.
    private static Control CreateItemPanel(
        AppState state,
        string titleKey,
        ProgressItemEditor editor)
    {
        var content = new StackPanel
        {
            Spacing = 8,
            Children =
            {
                UiHelpers.CreateText(state.T(titleKey), 14, Avalonia.Media.FontWeight.SemiBold),
                new StackPanel
                {
                    Spacing = 4,
                    Children =
                    {
                        UiHelpers.CreateText(state.T("notebook_progress_label"), 13),
                        editor.Label
                    }
                },
                new StackPanel
                {
                    Spacing = 4,
                    Children =
                    {
                        UiHelpers.CreateText(state.T("notebook_progress_display_type"), 13),
                        editor.DisplayType
                    }
                },
                new StackPanel
                {
                    Spacing = 4,
                    Children =
                    {
                        UiHelpers.CreateText(state.T("notebook_progress_maximum"), 13),
                        editor.Maximum
                    }
                }
            }
        };
        return UiHelpers.CreateBox(content, 10);
    }
}
