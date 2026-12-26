using System;
using AppLib.Buttons;
using AppLib.Modals;
using SilverDashboard.Core;
using SilverDashboard.Models;
using SilverDashboard.ViewModels;

namespace SilverDashboard.Views;

/// @brief Builds the task-title editing dialog.
public static class TodoEditModalContent
{
    /// @brief Creates a modal for editing a task title.
    /// @param state Shared application state and localization.
    /// @param todo Task whose current title is shown.
    /// @param onSaved Callback receiving the validated title.
    /// @return Configured task-edit modal.
    public static SmallModal Create(AppState state, TodoItem todo, Action<string> onSaved)
    {
        var titleInput = UiHelpers.CreateInput(
            state,
            state.T("todo_edit_placeholder"),
            todo.Title);

        SmallModal? modal = null;

        var cancelButton = new CancelButton(state.T("btn_cancel"));
        cancelButton.Click += (_, _) => modal?.Close();

        var saveButton = new AllowButton(state.T("btn_save"));
        saveButton.Click += (_, _) =>
        {
            var title = (titleInput.Text ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(title))
            {
                ErrorHandler.ShowError("EMPTY_NAME");
                return;
            }

            onSaved(title);
            modal?.Close();
        };

        modal = new SmallModal(
            state.T("todo_edit_modal_title"),
            titleInput,
            360,
            480,
            cancelButton,
            saveButton);

        return modal;
    }
}
