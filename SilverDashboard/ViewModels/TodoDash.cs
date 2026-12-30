using System;
using System.Collections.Generic;
using System.Linq;
using AppLib.Buttons;
using AppLib.ContextMenus;
using AppLib.DragAndDrop;
using AppLib.Modals;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using SilverDashboard.Core;
using SilverDashboard.Models;
using SilverDashboard.Services;
using SilverDashboard.Views;

namespace SilverDashboard.ViewModels;

/// @brief Displays, edits, and reorders tasks across pinned and secondary lists.
public class TodoDash : IWorkspaceContent, IDisposable
{
    private const string DragDataKey = "silverdashboard-todo-id";

    private readonly AppState _state;
    private readonly DragDropPreview _dragDropPreview;
    private readonly Action<SmallModal> _showModal;
    private readonly Grid _root;
    private readonly List<DragDropSource> _dragSources = new();
    private readonly List<DragDropAutoScroll> _autoScrollers = new();
    private readonly Dictionary<string, Border> _todoCards = new();
    private readonly Dictionary<bool, StackPanel> _todoLists = new();
    private bool _isActive;
    private bool _disposed;

    public string Id => "todo_dash";
    public string Title => _state.T("sidebar_todo_dash");
    public string Icon => "✓";
    public IBrush AccentBorderBrush => Setting.GetAccentBrush();

    /// @brief Creates the task dashboard and subscribes to task and accent changes.
    /// @param state Shared task and localization state.
    /// @param dragDropPreview Preview manager used during task dragging.
    /// @param showModal Callback used to display task edit dialogs.
    public TodoDash(AppState state, DragDropPreview dragDropPreview, Action<SmallModal> showModal)
    {
        _state = state;
        _dragDropPreview = dragDropPreview;
        _showModal = showModal;

        _root = new Grid
        {
            Margin = new Thickness(16),
            RowDefinitions = new RowDefinitions("Auto,*"),
            ColumnDefinitions = new ColumnDefinitions("*,1.2*"),
            ColumnSpacing = 12,
            RowSpacing = 12
        };

        _state.TodosChanged += OnDataChanged;
        Setting.AccentColorChanged += OnDataChanged;
    }

    /// @brief Gets the root control for the task dashboard.
    /// @return Task dashboard control.
    public Control GetView() => _root;

    /// @brief Rebuilds the task lists when the workspace activates this view.
    public void OnActivated()
    {
        if (_disposed)
            return;

        _isActive = true;
        _ = _state.EnsureTodosLoadedAsync();
        Rebuild();
    }

    /// @brief Releases task cards and drag registrations when leaving this view.
    public bool OnDeactivated()
    {
        if (_disposed || !_isActive)
            return true;

        _isActive = false;
        DisposeDragSources();
        _todoCards.Clear();
        _todoLists.Clear();
        _root.Children.Clear();
        return true;
    }

    /// @brief Unsubscribes events, removes drag registrations, and releases visual state.
    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        _state.TodosChanged -= OnDataChanged;
        Setting.AccentColorChanged -= OnDataChanged;
        DisposeDragSources();
        _todoCards.Clear();
        _todoLists.Clear();
        _root.Children.Clear();
    }

    /// @brief Recreates both task columns from the current application state.
    private void Rebuild()
    {
        if (_disposed)
            return;

        DisposeDragSources();
        _todoCards.Clear();
        _todoLists.Clear();
        _root.Children.Clear();

        var header = UiHelpers.CreateText(_state.T("tododash_title"), 22, FontWeight.Bold);
        Grid.SetRow(header, 0);
        Grid.SetColumnSpan(header, 2);
        _root.Children.Add(header);

        // Pinned tasks are shown on the left.
        var mainCol = BuildColumn(isMain: true);
        Grid.SetRow(mainCol, 1);
        Grid.SetColumn(mainCol, 0);
        _root.Children.Add(mainCol);

        var secondaryCol = BuildColumn(isMain: false);
        Grid.SetRow(secondaryCol, 1);
        Grid.SetColumn(secondaryCol, 1);
        _root.Children.Add(secondaryCol);
    }

    /// @brief Builds one task column, including its add form, list, and drop target.
    /// @param isMain True for the pinned column; false for the secondary column.
    /// @return Column control.
    private Border BuildColumn(bool isMain)
    {
        var items = _state.Todos
            .Where(t => t.IsMain == isMain)
            .OrderBy(t => t.IsCompleted)
            .ToList();

        var title = UiHelpers.CreateText(
            isMain ? _state.T("todo_main_title") : _state.T("todo_secondary_title"),
            16,
            FontWeight.SemiBold);

        var addInput = UiHelpers.CreateInput(_state, _state.T("todo_add_placeholder"));
        var addBtn = new AllowButton(_state.T("btn_add"));

        /// @brief Adds the text currently entered in the column's task input.
        void DoAdd()
        {
            var text = (addInput.Text ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(text))
                return;

            _state.Todos.Add(new TodoItem
            {
                Title = text,
                IsMain = isMain,
                IsCompleted = false
            });
            _state.SaveAndNotifyTodos();
        }

        addBtn.Click += (_, _) => DoAdd();
        addInput.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                DoAdd();
                e.Handled = true;
            }
        };

        var addRow = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
            ColumnSpacing = 8
        };
        Grid.SetColumn(addInput, 0);
        Grid.SetColumn(addBtn, 1);
        addRow.Children.Add(addInput);
        addRow.Children.Add(addBtn);

        var listStack = new StackPanel { Spacing = 8 };

        if (items.Count == 0)
        {
            listStack.Children.Add(UiHelpers.CreateText(
                isMain ? _state.T("todo_empty") : _state.T("todo_empty_secondary"),
                13,
                secondary: true));
        }
        else
        {
            foreach (var todo in items)
            {
                var card = BuildTodoCard(todo);
                _todoCards[todo.Id] = card;
                listStack.Children.Add(card);
            }
        }
        _todoLists[isMain] = listStack;

        var scroll = new ScrollViewer
        {
            Content = listStack,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            AllowAutoHide = false
        };
        _autoScrollers.Add(DragDropAutoScroll.Attach(scroll, DragDataKey + ":"));

        var colGrid = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,Auto,*"),
            RowSpacing = 10
        };
        Grid.SetRow(title, 0);
        Grid.SetRow(addRow, 1);
        Grid.SetRow(scroll, 2);
        colGrid.Children.Add(title);
        colGrid.Children.Add(addRow);
        colGrid.Children.Add(scroll);

        var columnBox = UiHelpers.CreateBox(colGrid, 14, isMain ? Setting.GetAccentBrush() : null);

        // Enable Drag & Drop target on the entire column
        DragDrop.SetAllowDrop(columnBox, true);
        columnBox.AddHandler(DragDrop.DragOverEvent, (_, e) =>
        {
            var payload = e.DataTransfer.TryGetValue(DataFormat.Text);
            if (payload?.StartsWith(DragDataKey + ":", StringComparison.Ordinal) == true)
            {
                var sourceId = payload[(DragDataKey.Length + 1)..];
                PreviewTodoAtColumnEnd(sourceId, isMain);
                e.DragEffects = DragDropEffects.Move;
                e.Handled = true;
            }
        });
        columnBox.AddHandler(DragDrop.DropEvent, (_, e) =>
        {
            var payload = e.DataTransfer.TryGetValue(DataFormat.Text);
            if (payload != null && payload.StartsWith(DragDataKey + ":", StringComparison.Ordinal))
            {
                var id = payload[(DragDataKey.Length + 1)..];
                var todo = _state.Todos.FirstOrDefault(t => t.Id == id);
                MoveTodoToColumnEnd(todo, isMain);
                e.Handled = true;
            }
        });

        return columnBox;
    }

    /// @brief Builds a task card with completion, move, edit, delete, and drag behavior.
    /// @param todo Task represented by the card.
    /// @return Configured task card.
    private Border BuildTodoCard(TodoItem todo)
    {
        var check = new CheckBox
        {
            IsChecked = todo.IsCompleted,
            VerticalAlignment = VerticalAlignment.Center,
            Cursor = new Cursor(StandardCursorType.Hand)
        };
        check.IsCheckedChanged += (_, _) =>
        {
            todo.IsCompleted = check.IsChecked ?? false;
            _state.SaveAndNotifyTodos();
        };

        var text = new TextBlock
        {
            Text = todo.Title,
            TextWrapping = TextWrapping.Wrap,
            TextDecorations = todo.IsCompleted ? TextDecorations.Strikethrough : null,
            FontSize = 13,
            VerticalAlignment = VerticalAlignment.Center
        };
        text.Bind(TextBlock.ForegroundProperty, text.GetResourceObservable(todo.IsCompleted ? "TextSecondaryBrush" : "TextPrimaryBrush"));

        var moveBtn = new OnlyIconButton(string.Empty, todo.IsMain ? _state.T("todo_move_to_secondary") : _state.T("todo_move_to_main"))
        {
            Density = SidebarButtonDensity.Compact
        };
        moveBtn.SetIconControl(AppIconService.CreateImage("pin", 16));
        moveBtn.Click += (_, _) =>
        {
            todo.IsMain = !todo.IsMain;
            _state.SaveAndNotifyTodos();
        };

        var optionsBtn = new OnlyIconButton(string.Empty, _state.T("todo_task_options"))
        {
            Density = SidebarButtonDensity.Compact
        };
        optionsBtn.SetIconControl(AppIconService.CreateImage("context_vertical", 16));
        var optionsMenu = new MenuContext();
        optionsMenu
            .AddItem(_state.T("btn_edit"), () => ShowEditTodoModal(todo))
            .AddSeparator()
            .AddItem(_state.T("btn_delete"), () =>
            {
                _state.Todos.Remove(todo);
                _state.SaveAndNotifyTodos();
            }, isDestructive: true);
        optionsBtn.Click += (_, _) => optionsMenu.ShowAt(optionsBtn);

        var row = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto,Auto"),
            ColumnSpacing = 8
        };
        Grid.SetColumn(check, 0);
        Grid.SetColumn(text, 1);
        Grid.SetColumn(moveBtn, 2);
        Grid.SetColumn(optionsBtn, 3);
        row.Children.Add(check);
        row.Children.Add(text);
        row.Children.Add(moveBtn);
        row.Children.Add(optionsBtn);

        var card = new Border
        {
            CornerRadius = new CornerRadius(6),
            BorderThickness = new Thickness(2),
            Padding = new Thickness(8, 6),
            Child = row,
            Cursor = new Cursor(StandardCursorType.SizeAll)
        };
        card.Bind(Border.BackgroundProperty, card.GetResourceObservable("BgSurfaceBrush"));
        card.Bind(Border.BorderBrushProperty, card.GetResourceObservable("BorderSubtleBrush"));

        DragDrop.SetAllowDrop(card, true);
        card.AddHandler(DragDrop.DragOverEvent, (_, e) =>
        {
            var payload = e.DataTransfer.TryGetValue(DataFormat.Text);
            if (payload?.StartsWith(DragDataKey + ":", StringComparison.Ordinal) == true)
            {
                var sourceId = payload[(DragDataKey.Length + 1)..];
                PreviewTodoAtCard(sourceId, todo, e.GetPosition(card).Y > card.Bounds.Height / 2);
                e.DragEffects = DragDropEffects.Move;
                e.Handled = true;
            }
        });
        card.AddHandler(DragDrop.DropEvent, (_, e) =>
        {
            var payload = e.DataTransfer.TryGetValue(DataFormat.Text);
            if (payload?.StartsWith(DragDataKey + ":", StringComparison.Ordinal) == true)
            {
                var sourceId = payload[(DragDataKey.Length + 1)..];
                ReorderTodo(
                    sourceId,
                    todo,
                    e.GetPosition(card).Y > card.Bounds.Height / 2);
                e.Handled = true;
            }
        });

        // Drag start for easy dragging between Main and Secondary areas
        _dragSources.Add(DragDropSource.Attach(
            card,
            () =>
            {
                var data = new DataTransfer();
                data.Add(DataTransferItem.Create(DataFormat.Text, $"{DragDataKey}:{todo.Id}"));
                return data;
            },
            DragDropEffects.Move,
            DragDropActivationMode.DragGesture,
            canStart: e =>
                e.Source is not Visual source ||
                (source.FindAncestorOfType<Button>(includeSelf: true) == null &&
                 source.FindAncestorOfType<CheckBox>(includeSelf: true) == null),
            preview: _dragDropPreview));

        return card;
    }

    /// @brief Opens an editor and persists the task title when it is saved.
    /// @param todo Task to edit.
    private void ShowEditTodoModal(TodoItem todo)
    {
        _showModal(TodoEditModalContent.Create(
            _state,
            todo,
            title =>
            {
                todo.Title = title;
                _state.SaveAndNotifyTodos();
            }));
    }

    /// @brief Moves a task before or after another task and persists the new order.
    /// @param sourceId Identifier of the task being moved.
    /// @param target Destination task.
    /// @param insertAfter Whether to position the source after the target.
    private void ReorderTodo(string sourceId, TodoItem target, bool insertAfter)
    {
        if (sourceId == target.Id)
            return;

        var source = _state.Todos.FirstOrDefault(item => item.Id == sourceId);
        if (source == null || !_state.Todos.Contains(target))
            return;

        source.IsMain = target.IsMain;
        _state.Todos.Remove(source);
        var targetIndex = _state.Todos.IndexOf(target);
        _state.Todos.Insert(targetIndex + (insertAfter ? 1 : 0), source);
        _state.SaveAndNotifyTodos();
    }

    /// @brief Repositions a task card visually to preview a drop beside another task.
    /// @param sourceId Identifier of the dragged task.
    /// @param target Destination task.
    /// @param insertAfter Whether the preview belongs after the target.
    private void PreviewTodoAtCard(string sourceId, TodoItem target, bool insertAfter)
    {
        if (!_todoCards.TryGetValue(sourceId, out var sourceCard) ||
            !_todoCards.TryGetValue(target.Id, out var targetCard) ||
            !_todoLists.TryGetValue(target.IsMain, out var targetList) ||
            sourceCard == targetCard)
            return;

        MoveTodoCardVisual(sourceCard, targetList, targetCard, insertAfter);
    }

    /// @brief Previews moving a task to the end of a selected column.
    /// @param sourceId Identifier of the dragged task.
    /// @param isMain True for the pinned column; false for the secondary column.
    private void PreviewTodoAtColumnEnd(string sourceId, bool isMain)
    {
        if (_todoCards.TryGetValue(sourceId, out var sourceCard) &&
            _todoLists.TryGetValue(isMain, out var targetList))
        {
            MoveTodoCardVisual(sourceCard, targetList, null, insertAfter: true);
        }
    }

    /// @brief Moves a card control within or between task lists for drag feedback.
    /// @param sourceCard Card being repositioned.
    /// @param targetList List receiving the card.
    /// @param targetCard Optional card used as the insertion reference.
    /// @param insertAfter Whether to insert after the reference card.
    private static void MoveTodoCardVisual(
        Border sourceCard,
        StackPanel targetList,
        Border? targetCard,
        bool insertAfter)
    {
        if (targetCard == null &&
            targetList.Children.Count == 1 &&
            targetList.Children[0] is TextBlock)
        {
            targetList.Children.Clear();
        }

        if (sourceCard.Parent is not StackPanel currentList)
            return;

        if (ReferenceEquals(currentList, targetList) && targetCard != null)
        {
            var sourceIndex = currentList.Children.IndexOf(sourceCard);
            var adjacentTargetIndex = currentList.Children.IndexOf(targetCard);
            if ((!insertAfter && sourceIndex + 1 == adjacentTargetIndex) ||
                (insertAfter && sourceIndex == adjacentTargetIndex + 1))
                return;
        }

        currentList.Children.Remove(sourceCard);
        if (targetCard == null)
        {
            targetList.Children.Add(sourceCard);
            return;
        }

        var targetIndex = targetList.Children.IndexOf(targetCard);
        if (targetIndex >= 0)
            targetList.Children.Insert(targetIndex + (insertAfter ? 1 : 0), sourceCard);
    }

    /// @brief Moves a task to the end of a pinned or secondary column and saves it.
    /// @param todo Task to move; null is ignored.
    /// @param isMain True for the pinned column; false for the secondary column.
    private void MoveTodoToColumnEnd(TodoItem? todo, bool isMain)
    {
        if (todo == null)
            return;

        _state.Todos.Remove(todo);
        todo.IsMain = isMain;
        var lastInColumnIndex = _state.Todos.FindLastIndex(item => item.IsMain == isMain);
        _state.Todos.Insert(lastInColumnIndex + 1, todo);
        _state.SaveAndNotifyTodos();
    }

    /// @brief Rebuilds task views after task data changes.
    private void OnDataChanged(object? sender, EventArgs e)
    {
        if (_isActive)
            Rebuild();
    }

    /// @brief Disposes all drag registrations owned by the task cards.
    private void DisposeDragSources()
    {
        foreach (var dragSource in _dragSources)
            dragSource.Dispose();
        _dragSources.Clear();
        foreach (var autoScroller in _autoScrollers)
            autoScroller.Dispose();
        _autoScrollers.Clear();
    }
}
