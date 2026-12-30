using System;
using System.Collections.Generic;
using System.Linq;
using AppLib.Buttons;
using AppLib.ContextMenus;
using AppLib.DragAndDrop;
using AppLib.Modals;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Interactivity;
using Avalonia.Threading;
using SilverDashboard.Models;
using SilverDashboard.Services;
using SilverDashboard.Views;

namespace SilverDashboard.ViewModels;

/// @brief Edits notebook blocks and manages persistence, selection, formatting, and drag operations.
/// @details Full notebook content is loaded while active and saved through a debounced timer.
public class Notebook : IWorkspaceContent, IDisposable
{
    private const string BlockDragKey = "silverdashboard-nb-block-id";
    private static readonly (string LabelKey, string Hex)[] TableBackgroundColors =
    [
        ("notebook_color_red", "#E6B8AF"),
        ("notebook_color_orange", "#F9CB9C"),
        ("notebook_color_yellow", "#FFE599"),
        ("notebook_color_green", "#B6D7A8"),
        ("notebook_color_cyan", "#A2C4C9"),
        ("notebook_color_blue", "#A4C2F4"),
        ("notebook_color_purple", "#B4A7D6"),
        ("notebook_color_pink", "#EAD1DC"),
        ("notebook_color_gray", "#D9D9D9")
    ];

    /// @brief Identifies a table cell by zero-based row and column.
    private readonly record struct TableCellPosition(int Row, int Column);

    /// @brief Identifies a cell editor within a notebook block.
    private readonly record struct TableTextCellAddress(string BlockId, int Row, int Column);

    /// @brief Stores the selected character range within a table cell.
    private readonly record struct TableTextSelection(int Start, int End);

    /// @brief Describes the rectangular bounds of a selected group of table cells.
    private readonly record struct TableSelectionRange(int FirstRow, int LastRow, int FirstColumn, int LastColumn)
    {
        public int RowSpan => LastRow - FirstRow + 1;
        public int ColumnSpan => LastColumn - FirstColumn + 1;
    }

    private readonly AppState _state;
    private readonly DragDropPreview _dragDropPreview;
    private readonly DragDropAutoScroll _dragDropAutoScroll;
    private readonly Action<SmallModal> _showSmallModal;
    private readonly ScrollViewer _scrollView;
    private readonly StackPanel _root;
    private readonly DispatcherTimer _saveTimer;
    private readonly List<DragDropSource> _dragSources = new();
    private readonly Dictionary<string, Border> _blockCards = new();
    private readonly HashSet<string> _editingTableBlocks = new();
    private readonly Dictionary<string, HashSet<TableCellPosition>> _tableSelections = new();
    private readonly Dictionary<string, TableCellPosition> _tableSelectionAnchors = new();
    private readonly Dictionary<string, Dictionary<TableCellPosition, Border>> _tableCellBorders = new();
    private readonly Dictionary<string, StandardButton> _tableMergeButtons = new();
    private readonly Dictionary<string, List<Button>> _tableFormatButtons = new();
    private readonly Dictionary<string, List<Button>> _tableTextFormatButtons = new();
    private readonly Dictionary<string, NumericUpDown> _tableWidthInputs = new();
    private readonly Dictionary<string, List<Button>> _tableWidthButtons = new();
    private readonly HashSet<string> _tableWidthUpdating = new();
    private readonly Dictionary<TableTextCellAddress, TextBox> _tableCellEditors = new();
    private readonly Dictionary<TableTextCellAddress, TextBlock> _tableCellTextViews = new();
    private readonly Dictionary<TableTextCellAddress, TableTextSelection> _tableTextSelections = new();
    private TableTextCellAddress? _activeTextCell;
    private NotebookData? _loadedData;
    private bool _hasPendingChanges;
    private bool _disposed;
    private bool _isActive;

    public NotebookData Metadata { get; }
    private NotebookData Data => _loadedData ?? throw new InvalidOperationException("Notebook content is not loaded.");

    public string Id => Metadata.Id;
    public string Title => Metadata.Name;
    public string Icon => NotebookIconService.NormalizeIconName(Metadata.Icon);
    public IBrush AccentBorderBrush => UiHelpers.ParseBrush(Metadata.ColorHex);

    /// @brief Creates a notebook view model and initializes its debounced save timer.
    /// @param state Shared application state used for loading and saving.
    /// @param data Metadata identifying the notebook.
    /// @param dragDropPreview Preview manager used during block dragging.
    /// @param showSmallModal Callback used to display notebook dialogs.
    public Notebook(
        AppState state,
        NotebookData data,
        DragDropPreview dragDropPreview,
        Action<SmallModal> showSmallModal)
    {
        _state = state;
        _dragDropPreview = dragDropPreview;
        _showSmallModal = showSmallModal;
        Metadata = data;

        _root = new StackPanel
        {
            Spacing = 12,
            Margin = new Thickness(16)
        };

        _scrollView = new ScrollViewer
        {
            Content = _root,
            Background = Brushes.Transparent,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            AllowAutoHide = false
        };

        DragDrop.SetAllowDrop(_scrollView, true);
        _scrollView.AddHandler(DragDrop.DragOverEvent, (_, e) =>
        {
            var payload = e.DataTransfer.TryGetValue(DataFormat.Text);
            if (payload?.StartsWith(BlockDragKey + ":", StringComparison.Ordinal) == true)
            {
                e.DragEffects = DragDropEffects.Move;
                e.Handled = true;
            }
        });
        _scrollView.AddHandler(DragDrop.DropEvent, (_, e) =>
        {
            var payload = e.DataTransfer.TryGetValue(DataFormat.Text);
            if (payload?.StartsWith(BlockDragKey + ":", StringComparison.Ordinal) == true)
            {
                CommitPreviewedBlockOrder();
                e.Handled = true;
            }
        });
        _dragDropAutoScroll = DragDropAutoScroll.Attach(_scrollView, BlockDragKey + ":");

        _saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        _saveTimer.Tick += OnSaveTimerTick;
    }

    /// @brief Gets the scrollable notebook view.
    /// @return Notebook control.
    public Control GetView() => _scrollView;

    /// @brief Loads notebook content on demand and builds its view when activated.
    public void OnActivated()
    {
        if (_disposed || _isActive)
            return;

        if (_loadedData == null)
        {
            var notebook = _state.LoadNotebook(Metadata);
            if (notebook == null)
                return;

            _loadedData = notebook;
        }

        _isActive = true;
        Rebuild();
        if (_hasPendingChanges)
            _saveTimer.Start();
    }

    /// @brief Saves pending changes and releases loaded content when deactivation is allowed.
    /// @return True when deactivation succeeds; false when pending changes cannot be saved.
    public bool OnDeactivated()
    {
        if (_disposed || !_isActive)
            return true;

        if (!FlushPendingSave())
            return false;

        _isActive = false;
        DisposeDragSources();
        _blockCards.Clear();
        _editingTableBlocks.Clear();
        ClearTableInteractionState();
        _root.Children.Clear();
        _loadedData = null;
        return true;
    }

    /// @brief Copies current catalog metadata into loaded content and refreshes the active view.
    public void RefreshMetadata()
    {
        if (_disposed || _loadedData == null)
            return;

        DataStore.CopyMetadata(Metadata, _loadedData);
        if (_isActive)
            Rebuild();
    }

    /// @brief Immediately persists pending changes when notebook content is loaded.
    /// @return True when there are no pending changes or they were saved successfully.
    public bool FlushChanges()
    {
        return _disposed || _loadedData == null || FlushPendingSave();
    }

    /// @brief Saves pending changes and releases timers, drag sources, and view references.
    public void Dispose()
    {
        if (_disposed)
            return;

        FlushPendingSave();
        _disposed = true;
        _saveTimer.Stop();
        _saveTimer.Tick -= OnSaveTimerTick;
        _dragDropAutoScroll.Dispose();
        DisposeDragSources();
        _blockCards.Clear();
        _editingTableBlocks.Clear();
        ClearTableInteractionState();
        _root.Children.Clear();
        _loadedData = null;
        _scrollView.Content = null;
    }

    /// @brief Reorders notebook blocks and immediately persists the new order.
    /// @param sourceId Identifier of the block being moved.
    /// @param targetId Identifier of the destination block.
    /// @param insertAfter Whether to move the source after the destination.
    private void ReorderBlock(string sourceId, string targetId, bool insertAfter)
    {
        if (sourceId == targetId)
        {
            CommitPreviewedBlockOrder();
            return;
        }

        var sourceIdx = Data.Blocks.FindIndex(b => b.Id == sourceId);
        var targetIdx = Data.Blocks.FindIndex(b => b.Id == targetId);
        if (sourceIdx < 0 || targetIdx < 0)
            return;

        var item = Data.Blocks[sourceIdx];
        Data.Blocks.RemoveAt(sourceIdx);
        targetIdx = Data.Blocks.FindIndex(b => b.Id == targetId);
        Data.Blocks.Insert(targetIdx + (insertAfter ? 1 : 0), item);
        SaveImmediately();
        Rebuild();
    }

    /// @brief Persists the block order currently previewed in the view when dropped outside a target card.
    private void CommitPreviewedBlockOrder()
    {
        if (Data.Blocks.Count <= 1)
            return;

        var cardToBlock = new Dictionary<Control, NotebookBlock>(_blockCards.Count);
        foreach (var block in Data.Blocks)
        {
            if (_blockCards.TryGetValue(block.Id, out var card))
                cardToBlock[card] = block;
        }

        var reordered = new List<NotebookBlock>(Data.Blocks.Count);
        foreach (var child in _root.Children)
        {
            if (cardToBlock.TryGetValue(child, out var block))
                reordered.Add(block);
        }

        if (reordered.Count != Data.Blocks.Count)
            return;

        var changed = false;
        for (var i = 0; i < reordered.Count; i++)
        {
            if (!ReferenceEquals(Data.Blocks[i], reordered[i]))
            {
                changed = true;
                break;
            }
        }

        if (!changed)
            return;

        Data.Blocks.Clear();
        Data.Blocks.AddRange(reordered);
        SaveImmediately();
        Rebuild();
    }

    /// @brief Repositions block cards in the view to preview a drag-and-drop order.
    private void PreviewBlockOrder(string sourceId, string targetId, bool insertAfter)
    {
        if (!_blockCards.TryGetValue(sourceId, out var sourceCard) ||
            !_blockCards.TryGetValue(targetId, out var targetCard) ||
            sourceCard == targetCard)
            return;

        var oldIndex = _root.Children.IndexOf(sourceCard);
        var targetIndex = _root.Children.IndexOf(targetCard);
        if ((!insertAfter && oldIndex + 1 == targetIndex) ||
            (insertAfter && oldIndex == targetIndex + 1))
            return;

        _root.Children.Remove(sourceCard);
        targetIndex = _root.Children.IndexOf(targetCard);
        _root.Children.Insert(targetIndex + (insertAfter ? 1 : 0), sourceCard);
    }

    /// @brief Reconstructs notebook controls from the currently loaded blocks.
    private void Rebuild()
    {
        if (_disposed)
            return;

        DisposeDragSources();
        _blockCards.Clear();
        _tableCellBorders.Clear();
        _tableMergeButtons.Clear();
        _tableFormatButtons.Clear();
        _tableTextFormatButtons.Clear();
        _tableWidthInputs.Clear();
        _tableWidthButtons.Clear();
        _tableWidthUpdating.Clear();
        _tableCellEditors.Clear();
        _tableCellTextViews.Clear();
        _activeTextCell = null;
        _root.Children.Clear();

        var titleText = UiHelpers.CreateText(Data.Name, 22, FontWeight.Bold);
        var titleWithIcon = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 10,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new Image
                {
                    Source = NotebookIconService.GetBitmap(Data.Icon),
                    Width = 28,
                    Height = 28,
                    Stretch = Stretch.Uniform
                },
                titleText
            }
        };

        var addWidgetBtn = new StandardButton($"+ {_state.T("notebook_add_widget")}");
        var addWidgetMenu = new MenuContext();
        addWidgetMenu
            .AddItem(_state.T("notebook_add_text"), AddTextBlock)
            .AddItem(_state.T("notebook_add_table"), AddTableBlock)
            .AddItem(_state.T("notebook_add_progress"), AddProgressBlock)
            .AddItem(_state.T("notebook_add_graph"), AddGraphBlock);
        addWidgetBtn.Click += (_, _) => addWidgetMenu.ShowAt(addWidgetBtn);

        var toolbar = new DockPanel { LastChildFill = false };
        DockPanel.SetDock(titleWithIcon, Dock.Left);
        DockPanel.SetDock(addWidgetBtn, Dock.Right);
        toolbar.Children.Add(titleWithIcon);
        toolbar.Children.Add(addWidgetBtn);
        _root.Children.Add(toolbar);

        if (Data.Blocks.Count == 0)
        {
            _root.Children.Add(UiHelpers.CreateBox(
                UiHelpers.CreateText(_state.T("notebook_empty"), 13, secondary: true),
                16,
                AccentBorderBrush));
            return;
        }

        for (var i = 0; i < Data.Blocks.Count; i++)
        {
            var block = Data.Blocks[i];
            var inner = block.Type switch
            {
                NotebookBlockType.Text => BuildTextBlockContent(block),
                NotebookBlockType.Progress => BuildProgressBlockContent(block),
                NotebookBlockType.Graph => BuildGraphBlockContent(block),
                _ => BuildTableBlockContent(block)
            };

            var card = WrapWithReorderChrome(block, inner);
            _blockCards[block.Id] = card;
            _root.Children.Add(card);
        }
    }

    /// @brief Appends a blank text block and schedules persistence.
    private void AddTextBlock()
    {
        Data.Blocks.Add(new NotebookBlock
        {
            Type = NotebookBlockType.Text,
            Text = string.Empty
        });
        SaveImmediately();
        Rebuild();
    }

    /// @brief Appends a table block with its initial rows and columns.
    private void AddTableBlock()
    {
        Data.Blocks.Add(new NotebookBlock
        {
            Type = NotebookBlockType.Table,
            TableRows = new List<List<string>>
            {
                new() { "Column 1", "Column 2", "Column 3" },
                new() { "", "", "" },
                new() { "", "", "" }
            }
        });
        SaveImmediately();
        Rebuild();
    }

    /// @brief Appends a progress block with its initial progress item.
    private void AddProgressBlock()
    {
        Data.Blocks.Add(new NotebookBlock
        {
            Type = NotebookBlockType.Progress,
            ProgressItems = new List<NotebookProgressItem> { new() }
        });
        SaveImmediately();
        Rebuild();
    }

    /// @brief Appends a graph block with starter sample data points.
    private void AddGraphBlock()
    {
        Data.Blocks.Add(new NotebookBlock
        {
            Type = NotebookBlockType.Graph,
            GraphType = NotebookGraphType.Bar,
            GraphMinValue = 0,
            GraphPoints = new List<NotebookGraphPoint>
            {
                new() { Label = "A", X = 1, Y = 15 },
                new() { Label = "B", X = 2, Y = 30 },
                new() { Label = "C", X = 3, Y = 22 }
            }
        });
        SaveImmediately();
        Rebuild();
    }

    /// @brief Wraps block content with its card, drag handle, and ordering controls.
    private Border WrapWithReorderChrome(NotebookBlock block, Control inner)
    {
        var dragHandle = new Border
        {
            Child = AppIconService.CreateImage("drag_and_drop", 16),
            Padding = new Thickness(4, 2),
            Cursor = new Cursor(StandardCursorType.SizeAll)
        };
        var rightControls = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 2,
            VerticalAlignment = VerticalAlignment.Center
        };

        if (block.Type is NotebookBlockType.Table or NotebookBlockType.Progress or NotebookBlockType.Graph)
        {
            var isEditing = block.Type == NotebookBlockType.Table &&
                            _editingTableBlocks.Contains(block.Id);
            var editBtn = new OnlyIconButton(
                string.Empty,
                _state.T(isEditing ? "notebook_finish_editing" : "btn_edit"))
            {
                Density = SidebarButtonDensity.Classic,
                Width = double.NaN,
                Height = 28,
                MinWidth = 0,
                Padding = new Thickness(8, 4)
            };
            var pencilIcon = AppIconService.CreateImageFromAssetUri(
                "avares://SilverDashboard/Assets/icons/dash/monochrome/pencil.svg",
                16);
            editBtn.SetIconControl(pencilIcon);
            editBtn.Width = double.NaN;
            editBtn.Height = 28;
            editBtn.MinWidth = 0;
            editBtn.Padding = new Thickness(8, 4);

            var editLabel = new TextBlock
            {
                Text = _state.T("btn_edit"),
                FontSize = 13,
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = editBtn.Foreground
            };
            editBtn.PropertyChanged += (_, e) =>
            {
                if (e.Property == Button.ForegroundProperty)
                    editLabel.Foreground = editBtn.Foreground;
            };
            editBtn.Content = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 6,
                VerticalAlignment = VerticalAlignment.Center,
                Children = { pencilIcon, editLabel }
            };
            editBtn.Click += (_, _) =>
            {
                if (block.Type == NotebookBlockType.Table)
                {
                    if (!_editingTableBlocks.Add(block.Id))
                    {
                        _editingTableBlocks.Remove(block.Id);
                        _tableSelections.Remove(block.Id);
                        if (_activeTextCell?.BlockId == block.Id)
                            _activeTextCell = null;
                    }
                    Rebuild();
                    return;
                }

                if (block.Type == NotebookBlockType.Graph)
                {
                    var graphModal = NotebookGraphEditModalContent.Create(
                        _state,
                        block,
                        (title, graphType, minValue, points) =>
                        {
                            block.GraphTitle = title;
                            block.GraphType = graphType;
                            block.GraphMinValue = minValue;
                            block.GraphPoints = points;
                            SaveImmediately();
                            Rebuild();
                        });
                    _showSmallModal(graphModal);
                    return;
                }

                var modal = NotebookProgressEditModalContent.Create(
                    _state,
                    block,
                    (items, inputMode) =>
                    {
                        block.ProgressItems = items;
                        block.ProgressInputMode = inputMode;
                        SaveImmediately();
                        Rebuild();
                    });
                _showSmallModal(modal);
            };
            rightControls.Children.Add(editBtn);
        }

        var removeBtn = new OnlyIconButton(string.Empty, _state.T("notebook_delete_block"))
        {
            Density = SidebarButtonDensity.Compact
        };
        removeBtn.SetIconControl(AppIconService.CreateImage("trash", 16));
        var removeMenu = new MenuContext();
        removeMenu.AddItem(_state.T("btn_delete"), () =>
        {
            Data.Blocks.Remove(block);
            _editingTableBlocks.Remove(block.Id);
            ClearTableInteractionState(block.Id);
            SaveImmediately();
            Rebuild();
        }, isDestructive: true);
        removeBtn.Click += (_, _) => removeMenu.ShowAt(removeBtn);
        rightControls.Children.Add(removeBtn);

        var header = new DockPanel
        {
            LastChildFill = false,
            Margin = new Thickness(0, 0, 0, 6)
        };
        DockPanel.SetDock(dragHandle, Dock.Left);
        DockPanel.SetDock(rightControls, Dock.Right);
        header.Children.Add(dragHandle);
        header.Children.Add(rightControls);

        var container = new StackPanel
        {
            Spacing = 4,
            Children = { header, inner }
        };

        var box = UiHelpers.CreateBox(container, 10, AccentBorderBrush);
        _dragSources.Add(DragDropSource.Attach(
            box,
            () =>
            {
                var transfer = new DataTransfer();
                transfer.Add(DataTransferItem.Create(DataFormat.Text, $"{BlockDragKey}:{block.Id}"));
                return transfer;
            },
            DragDropEffects.Move,
            DragDropActivationMode.Handle,
            handle: dragHandle,
            preview: _dragDropPreview));

        DragDrop.SetAllowDrop(box, true);
        box.AddHandler(DragDrop.DragOverEvent, (_, e) =>
        {
            var payload = e.DataTransfer.TryGetValue(DataFormat.Text);
            if (payload?.StartsWith(BlockDragKey + ":", StringComparison.Ordinal) == true)
            {
                var sourceId = payload[(BlockDragKey.Length + 1)..];
                PreviewBlockOrder(
                    sourceId,
                    block.Id,
                    e.GetPosition(box).Y > box.Bounds.Height / 2);
                e.DragEffects = DragDropEffects.Move;
                e.Handled = true;
            }
        });
        box.AddHandler(DragDrop.DropEvent, (_, e) =>
        {
            var payload = e.DataTransfer.TryGetValue(DataFormat.Text);
            if (payload != null && payload.StartsWith(BlockDragKey + ":", StringComparison.Ordinal))
            {
                var sourceId = payload[(BlockDragKey.Length + 1)..];
                ReorderBlock(sourceId, block.Id, e.GetPosition(box).Y > box.Bounds.Height / 2);
                e.Handled = true;
            }
        });

        return box;
    }

    /// @brief Builds editable text content and change handlers for a text block.
    private Control BuildTextBlockContent(NotebookBlock block)
    {
        var editor = UiHelpers.CreateInput(
            _state,
            _state.T("notebook_text_placeholder"),
            block.Text,
            free: true,
            acceptsReturn: true);
        editor.MinHeight = 84;
        editor.TextChanged += (_, _) =>
        {
            block.Text = editor.Text ?? string.Empty;
            QueueSave();
        };

        return editor;
    }

    /// @brief Builds progress indicators and editing controls for a progress block.
    /// @brief Builds the rendered chart view for a notebook graph block.
    /// @param block Graph block containing chart type, minimum value, and data points.
    /// @return Control displaying the graph or an empty-state hint.
    private Control BuildGraphBlockContent(NotebookBlock block)
    {
        var panel = new StackPanel
        {
            Spacing = 8
        };

        if (!string.IsNullOrWhiteSpace(block.GraphTitle))
            panel.Children.Add(UiHelpers.CreateText(block.GraphTitle, 15, FontWeight.SemiBold));

        if (block.GraphPoints == null || block.GraphPoints.Count == 0 ||
            (block.GraphType == NotebookGraphType.Pie && block.GraphPoints.All(p => p.Y <= 0)))
        {
            panel.Children.Add(UiHelpers.CreateText(_state.T("notebook_graph_empty"), 13, secondary: true));
            return panel;
        }

        var canvas = new NotebookGraphCanvas
        {
            GraphType = block.GraphType,
            MinValue = block.GraphMinValue,
            Points = block.GraphPoints,
            AccentBrush = AccentBorderBrush,
            Height = block.GraphType == NotebookGraphType.Pie ? 210 : 230,
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        panel.Children.Add(canvas);
        return panel;
    }

    private Control BuildProgressBlockContent(NotebookBlock block)
    {
        block.ProgressItems ??= new List<NotebookProgressItem>();
        if (block.ProgressItems.Count == 0)
            block.ProgressItems.Add(new NotebookProgressItem());
        if (block.ProgressItems.Count > 2)
            block.ProgressItems.RemoveRange(2, block.ProgressItems.Count - 2);

        var accentColor = Color.TryParse(Metadata.ColorHex, out var parsedAccent)
            ? parsedAccent
            : Color.Parse("#2563EB");
        var trackBrush = new SolidColorBrush(Color.FromArgb(
            48,
            accentColor.R,
            accentColor.G,
            accentColor.B));
        var widgetContent = new StackPanel { Spacing = 10 };

        for (var index = 0; index < block.ProgressItems.Count; index++)
        {
            var item = block.ProgressItems[index];
            item.Maximum = Math.Clamp(item.Maximum, 1, 1_000_000);
            item.Value = Math.Clamp(item.Value, 0, item.Maximum);
            var displayName = string.IsNullOrWhiteSpace(item.Label)
                ? _state.T(index == 0
                    ? "notebook_progress_item_one"
                    : "notebook_progress_item_two")
                : item.Label;
            var itemContent = new StackPanel { Spacing = 8 };
            itemContent.Children.Add(UiHelpers.CreateText(
                displayName,
                14,
                FontWeight.SemiBold));

            ProgressBar? bar = null;
            NotebookProgressRing? ring = null;
            TextBlock? valueSummary = null;
            TextBlock? percentSummary = null;
            TextBlock? ringPercent = null;

            if (item.DisplayType == NotebookProgressDisplayType.Circle)
            {
                ring = new NotebookProgressRing
                {
                    Width = 112,
                    Height = 112,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    TrackBrush = trackBrush,
                    ProgressBrush = AccentBorderBrush
                };
                ringPercent = new TextBlock
                {
                    FontSize = 16,
                    FontWeight = FontWeight.SemiBold,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                ringPercent.Bind(
                    TextBlock.ForegroundProperty,
                    ringPercent.GetResourceObservable("TextPrimaryBrush"));
                itemContent.Children.Add(new Grid
                {
                    Width = 112,
                    Height = 112,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Children = { ring, ringPercent }
                });
            }
            else
            {
                valueSummary = UiHelpers.CreateText(string.Empty, 13, FontWeight.SemiBold);
                percentSummary = UiHelpers.CreateText(string.Empty, 13, FontWeight.SemiBold);
                var summary = new Grid
                {
                    ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                    Children = { valueSummary, percentSummary }
                };
                Grid.SetColumn(percentSummary, 1);
                itemContent.Children.Add(summary);

                bar = new ProgressBar
                {
                    Minimum = 0,
                    Maximum = item.Maximum,
                    Value = item.Value,
                    Height = 14,
                    Foreground = AccentBorderBrush,
                    Background = trackBrush
                };
                itemContent.Children.Add(bar);
            }

            var input = new NumericUpDown
            {
                Minimum = block.ProgressInputMode == NotebookProgressInputMode.SetValue ? 0 : 1,
                Maximum = item.Maximum,
                Increment = 1,
                Value = block.ProgressInputMode == NotebookProgressInputMode.SetValue
                    ? item.Value
                    : 1,
                FormatString = "0",
                Width = 110
            };
            var isAddingPoints = block.ProgressInputMode == NotebookProgressInputMode.AddPoints;
            var applyButton = new StandardButton(
                $"{(isAddingPoints ? "+ " : string.Empty)}{_state.T(
                    isAddingPoints
                        ? "notebook_progress_add_action"
                        : "notebook_progress_set_action")}")
            {
                AccentBorderBrush = AccentBorderBrush,
                MinWidth = 96,
                Height = 34,
                Padding = new Thickness(12, 6)
            };
            if (!isAddingPoints)
                applyButton.SetIconControl(AppIconService.CreateImage("checkmark", 16));
            var inputRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 8,
                Children = { input, applyButton }
            };
            itemContent.Children.Add(inputRow);

            void RefreshDisplay()
            {
                var percent = (int)Math.Round(100d * item.Value / item.Maximum);
                if (bar != null)
                {
                    bar.Maximum = item.Maximum;
                    bar.Value = item.Value;
                    valueSummary!.Text = $"{item.Value} / {item.Maximum}";
                    percentSummary!.Text = $"{percent}%";
                }
                if (ring != null)
                {
                    ring.Progress = (double)item.Value / item.Maximum;
                    ringPercent!.Text = $"{percent}%";
                }
            }

            applyButton.Click += (_, _) =>
            {
                var enteredValue = (int)Math.Clamp(
                    Math.Round(input.Value ?? 0),
                    input.Minimum,
                    input.Maximum);
                item.Value = block.ProgressInputMode == NotebookProgressInputMode.SetValue
                    ? enteredValue
                    : Math.Min(item.Maximum, item.Value + enteredValue);
                if (block.ProgressInputMode == NotebookProgressInputMode.SetValue)
                    input.Value = item.Value;

                RefreshDisplay();
                SaveImmediately();
            };

            RefreshDisplay();
            widgetContent.Children.Add(UiHelpers.CreateBox(
                itemContent,
                10));
        }

        return widgetContent;
    }

    /// @brief Builds a table grid with cell editing, selection, formatting, and merge actions.
    private Control BuildTableBlockContent(NotebookBlock block)
    {
        var isEditing = _editingTableBlocks.Contains(block.Id);
        block.TableColumnWidths ??= new List<double>();
        block.TableCellStyles ??= new List<NotebookTableCellStyle>();
        block.TableMerges ??= new List<NotebookTableMerge>();
        if (block.TableRows.Count == 0)
            block.TableRows.Add(new List<string> { "Col 1", "Col 2" });

        var colCount = block.TableRows.Max(r => r.Count);
        while (block.TableColumnWidths.Count < colCount)
            block.TableColumnWidths.Add(0);
        if (block.TableColumnWidths.Count > colCount)
            block.TableColumnWidths.RemoveRange(colCount, block.TableColumnWidths.Count - colCount);
        foreach (var row in block.TableRows)
        {
            while (row.Count < colCount)
                row.Add(string.Empty);
        }
        var rowCount = block.TableRows.Count;
        var merges = GetValidTableMerges(block, rowCount, colCount);

        var addRowBtn = new StandardButton(_state.T("notebook_add_row"));
        addRowBtn.Click += (_, _) =>
        {
            block.TableRows.Add(Enumerable.Repeat(string.Empty, colCount).ToList());
            SaveImmediately();
            Rebuild();
        };

        var remRowBtn = new StandardButton(_state.T("notebook_remove_row"));
        remRowBtn.IsEnabled = block.TableRows.Count > 1;
        remRowBtn.Click += (_, _) =>
        {
            if (block.TableRows.Count > 1)
            {
                block.TableRows.RemoveAt(block.TableRows.Count - 1);
                TrimTableRows(block);
                PruneTableSelection(block);
                SaveImmediately();
                Rebuild();
            }
        };

        var addColBtn = new StandardButton(_state.T("notebook_add_col"));
        addColBtn.Click += (_, _) =>
        {
            foreach (var r in block.TableRows)
                r.Add(string.Empty);
            block.TableColumnWidths.Add(0);
            SaveImmediately();
            Rebuild();
        };

        var remColBtn = new StandardButton(_state.T("notebook_remove_col"));
        remColBtn.IsEnabled = colCount > 1;
        remColBtn.Click += (_, _) =>
        {
            if (colCount > 1)
            {
                foreach (var r in block.TableRows)
                    r.RemoveAt(r.Count - 1);
                if (block.TableColumnWidths.Count > 0)
                    block.TableColumnWidths.RemoveAt(block.TableColumnWidths.Count - 1);
                TrimTableColumns(block, colCount - 1);
                PruneTableSelection(block);
                SaveImmediately();
                Rebuild();
            }
        };

        var widthInput = new NumericUpDown
        {
            Minimum = 5,
            Maximum = 2000,
            Increment = 5,
            Width = 72,
            FormatString = "0",
            PlaceholderText = "-",
            ShowButtonSpinner = false,
            Value = null
        };
        var widthDecrease = new OnlyIconButton(string.Empty, _state.T("notebook_width_decrease"))
        {
            Density = SidebarButtonDensity.Compact
        };
        widthDecrease.SetIconControl(AppIconService.CreateImage("arrow_up", 14, 180));
        var widthIncrease = new OnlyIconButton(string.Empty, _state.T("notebook_width_increase"))
        {
            Density = SidebarButtonDensity.Compact
        };
        widthIncrease.SetIconControl(AppIconService.CreateImage("arrow_up", 14));

        void SetSelectedColumnWidth(double width)
        {
            if (!_tableSelections.TryGetValue(block.Id, out var selection) || selection.Count == 0)
                return;
            width = Math.Clamp(width, 5, 2000);
            foreach (var position in selection
                         .Select(item => item.Column)
                         .Distinct())
            {
                if (position >= 0 && position < block.TableColumnWidths.Count)
                    block.TableColumnWidths[position] = width;
            }
            SaveImmediately();
        }

        widthDecrease.Click += (_, _) =>
        {
            var fixedWidth = block.TableColumnWidths
                .Where(width => width >= 5)
                .DefaultIfEmpty(100)
                .FirstOrDefault();
            var current = widthInput.Value is { } value
                ? (double)value
                : fixedWidth;
            SetSelectedColumnWidth(Math.Max(5, current - 5));
            _tableWidthUpdating.Add(block.Id);
            widthInput.Value = (decimal)Math.Max(5, current - 5);
            _tableWidthUpdating.Remove(block.Id);
            Rebuild();
        };
        widthIncrease.Click += (_, _) =>
        {
            var fixedWidth = block.TableColumnWidths
                .Where(width => width >= 5)
                .DefaultIfEmpty(100)
                .FirstOrDefault();
            var current = widthInput.Value is { } value
                ? (double)value
                : fixedWidth;
            SetSelectedColumnWidth(Math.Min(2000, current + 5));
            _tableWidthUpdating.Add(block.Id);
            widthInput.Value = (decimal)Math.Min(2000, current + 5);
            _tableWidthUpdating.Remove(block.Id);
            Rebuild();
        };
        widthInput.ValueChanged += (_, _) =>
        {
            if (!_tableWidthUpdating.Contains(block.Id) &&
                widthInput.Value is { } width)
            {
                SetSelectedColumnWidth((double)width);
                Rebuild();
            }
        };
        _tableWidthInputs[block.Id] = widthInput;
        _tableWidthButtons[block.Id] = [widthDecrease, widthIncrease];

        var mergeBtn = new StandardButton(_state.T("notebook_merge_cells"));
        ToolTip.SetTip(mergeBtn, _state.T("notebook_merge_cells_hint"));
        mergeBtn.Click += (_, _) => ToggleTableMerge(block);

        var highlightBtn = new StandardButton(_state.T("notebook_highlight_cells"));
        highlightBtn.Click += (_, _) => ToggleTableHighlight(block);

        var backgroundBtn = new OnlyIconButton(string.Empty, _state.T("notebook_cell_background"))
        {
            Density = SidebarButtonDensity.Compact
        };
        SetTableToolbarIcon(backgroundBtn, AppIconService.CreateImage("palette", 16));
        backgroundBtn.Click += (_, _) => ShowCellBackgroundPalette(block);

        var leftAlignBtn = CreateTableAlignmentButton(
            "text_align_side",
            "notebook_align_left",
            () => SetSelectedCellAlignment(block, "Left"));
        var centerAlignBtn = CreateTableAlignmentButton(
            "text_align_cent",
            "notebook_align_center",
            () => SetSelectedCellAlignment(block, "Center"));
        var rightAlignBtn = CreateTableAlignmentButton(
            "text_align_side",
            "notebook_align_right",
            () => SetSelectedCellAlignment(block, "Right"),
            mirrorHorizontally: true);
        var boldBtn = CreateTableAlignmentButton(
            "bold",
            "notebook_bold",
            () => ToggleSelectedTextFormat(block, isBold: true));
        var italicBtn = CreateTableAlignmentButton(
            "italic",
            "notebook_italic",
            () => ToggleSelectedTextFormat(block, isBold: false));
        boldBtn.PointerPressed += (_, _) => CaptureActiveTextSelection();
        italicBtn.PointerPressed += (_, _) => CaptureActiveTextSelection();

        _tableMergeButtons[block.Id] = mergeBtn;
        _tableFormatButtons[block.Id] =
        [
            mergeBtn,
            highlightBtn,
            backgroundBtn,
            leftAlignBtn,
            centerAlignBtn,
            rightAlignBtn
        ];
        _tableTextFormatButtons[block.Id] = [boldBtn, italicBtn];

        var tableStructureRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 4,
            IsVisible = isEditing,
            Children =
            {
                addRowBtn,
                remRowBtn,
                addColBtn,
                remColBtn,
                mergeBtn,
                widthInput,
                widthDecrease,
                widthIncrease
            }
        };
        var tableTextRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 4,
            IsVisible = isEditing,
            Children =
            {
                highlightBtn,
                backgroundBtn,
                leftAlignBtn,
                centerAlignBtn,
                rightAlignBtn,
                boldBtn,
                italicBtn
            }
        };
        UpdateTableSelectionActions(block);

        var tableGrid = new Grid
        {
            ColumnSpacing = 0,
            RowSpacing = 0
        };
        for (var c = 0; c < colCount; c++)
        {
            var width = block.TableColumnWidths[c];
            tableGrid.ColumnDefinitions.Add(width >= 5
                ? new ColumnDefinition(new GridLength(width, GridUnitType.Pixel))
                : new ColumnDefinition(GridLength.Star));
        }
        for (var r = 0; r < rowCount; r++)
            tableGrid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));

        var cellBorders = new Dictionary<TableCellPosition, Border>();
        for (var r = 0; r < rowCount; r++)
        {
            for (var c = 0; c < colCount; c++)
            {
                var position = new TableCellPosition(r, c);
                var merge = FindTableMerge(merges, r, c);
                if (merge != null && (merge.Row != r || merge.Column != c))
                    continue;

                var cellStyle = GetTableCellStyle(block, r, c);
                cellStyle.BoldRanges ??= new List<NotebookTableTextRange>();
                cellStyle.ItalicRanges ??= new List<NotebookTableTextRange>();
                var rowIdx = r;
                var colIdx = c;
                var cellAddress = new TableTextCellAddress(block.Id, r, c);
                var currentText = block.TableRows[r][c];
                var textView = new TextBlock
                {
                    TextWrapping = TextWrapping.Wrap,
                    TextAlignment = GetTextAlignment(cellStyle.HorizontalAlignment),
                    FontWeight = r == 0 ? FontWeight.SemiBold : FontWeight.Normal,
                    MinWidth = 0,
                    Margin = new Thickness(2, 4),
                    VerticalAlignment = VerticalAlignment.Center
                };
                RenderTableCellText(textView, currentText, cellStyle, isHeader: r == 0);
                var cellInput = UiHelpers.CreateInput(
                    _state,
                    string.Empty,
                    currentText,
                    free: true);
                cellInput.IsReadOnly = !isEditing;
                cellInput.Padding = new Thickness(2, 4);
                cellInput.FontWeight = r == 0 ? FontWeight.SemiBold : FontWeight.Normal;
                cellInput.TextAlignment = GetTextAlignment(cellStyle.HorizontalAlignment);
                cellInput.MinWidth = 0;
                if (!string.IsNullOrWhiteSpace(cellStyle.BackgroundColor) &&
                    Color.TryParse(cellStyle.BackgroundColor, out var backgroundColor))
                {
                    cellInput.Foreground = new SolidColorBrush(GetContrastingTextColor(backgroundColor));
                }
                else
                {
                    cellInput.Bind(
                        TextBox.ForegroundProperty,
                        cellInput.GetResourceObservable("TextPrimaryBrush"));
                }
                cellInput.IsVisible = false;
                cellInput.GotFocus += (_, _) =>
                {
                    _activeTextCell = cellAddress;
                    UpdateTableSelectionActions(block);
                };
                cellInput.LostFocus += (_, _) =>
                {
                    CaptureTableTextSelection(block, cellAddress, cellInput);
                    cellInput.IsVisible = false;
                    textView.IsVisible = true;
                };
                cellInput.PropertyChanged += (_, e) =>
                {
                    if (e.Property == TextBox.SelectionStartProperty ||
                        e.Property == TextBox.SelectionEndProperty)
                    {
                        CaptureTableTextSelection(block, cellAddress, cellInput);
                    }
                };
                cellInput.TextChanged += (_, _) =>
                {
                    var updatedText = cellInput.Text ?? string.Empty;
                    var previousText = block.TableRows[rowIdx][colIdx];
                    if (!string.Equals(previousText, updatedText, StringComparison.Ordinal))
                    {
                        var updatedStyle = GetOrCreateTableCellStyle(block, rowIdx, colIdx);
                        AdjustTextFormatRanges(updatedStyle.BoldRanges, previousText, updatedText);
                        AdjustTextFormatRanges(updatedStyle.ItalicRanges, previousText, updatedText);
                        block.TableRows[rowIdx][colIdx] = updatedText;
                        RenderTableCellText(textView, updatedText, updatedStyle, isHeader: rowIdx == 0);
                    }
                    QueueSave();
                };

                textView.PointerPressed += (_, e) =>
                {
                    if (!isEditing)
                        return;

                    _activeTextCell = cellAddress;
                    textView.IsVisible = false;
                    cellInput.IsVisible = true;
                    cellInput.Focus();
                    if (_tableTextSelections.TryGetValue(cellAddress, out var selection))
                    {
                        cellInput.SelectionStart = selection.Start;
                        cellInput.SelectionEnd = selection.End;
                    }
                    else
                    {
                        cellInput.CaretIndex = cellInput.Text?.Length ?? 0;
                    }
                    e.Handled = true;
                };

                var cellContent = new Grid
                {
                    ClipToBounds = true,
                    Children = { textView, cellInput }
                };
                var rowSpan = merge?.RowSpan ?? 1;
                var columnSpan = merge?.ColumnSpan ?? 1;
                var cellBorder = new Border
                {
                    Padding = new Thickness(0),
                    BorderThickness = GetNormalCellBorderThickness(r, c, rowCount, colCount),
                    ClipToBounds = true,
                    Child = cellContent
                };
                cellBorder.Bind(Border.BorderBrushProperty, cellBorder.GetResourceObservable("BorderSubtleBrush"));
                if (!string.IsNullOrWhiteSpace(cellStyle.BackgroundColor) &&
                    Color.TryParse(cellStyle.BackgroundColor, out var cellBackground))
                {
                    cellBorder.Background = new SolidColorBrush(cellBackground);
                }
                else
                {
                    cellBorder.Bind(
                        Border.BackgroundProperty,
                        cellBorder.GetResourceObservable("BgSurfaceBrush"));
                }
                if (!string.IsNullOrWhiteSpace(cellStyle.BackgroundColor) &&
                    Color.TryParse(cellStyle.BackgroundColor, out var cellTextBackground))
                {
                    var cellTextBrush = new SolidColorBrush(GetContrastingTextColor(cellTextBackground));
                    textView.Foreground = cellTextBrush;
                    cellInput.Foreground = cellTextBrush;
                }
                else
                {
                    textView.Bind(
                        TextBlock.ForegroundProperty,
                        textView.GetResourceObservable("TextPrimaryBrush"));
                }

                cellBorder.AddHandler(
                    InputElement.PointerPressedEvent,
                    (_, e) =>
                    {
                        if (!isEditing)
                            return;

                        SelectTableCells(
                            block,
                            position,
                            e.KeyModifiers.HasFlag(KeyModifiers.Shift));
                        _activeTextCell = cellAddress;
                        textView.IsVisible = false;
                        cellInput.IsVisible = true;
                        cellInput.Focus();
                        if (_tableTextSelections.TryGetValue(cellAddress, out var selection))
                        {
                            cellInput.SelectionStart = selection.Start;
                            cellInput.SelectionEnd = selection.End;
                        }
                        else
                        {
                            cellInput.CaretIndex = cellInput.Text?.Length ?? 0;
                        }
                        e.Handled = true;
                    },
                    RoutingStrategies.Bubble,
                    handledEventsToo: true);

                Grid.SetRow(cellBorder, r);
                Grid.SetColumn(cellBorder, c);
                if (rowSpan > 1)
                    Grid.SetRowSpan(cellBorder, rowSpan);
                if (columnSpan > 1)
                    Grid.SetColumnSpan(cellBorder, columnSpan);
                tableGrid.Children.Add(cellBorder);
                _tableCellEditors[cellAddress] = cellInput;
                _tableCellTextViews[cellAddress] = textView;

                for (var mergedRow = r; mergedRow < r + rowSpan; mergedRow++)
                {
                    for (var mergedColumn = c; mergedColumn < c + columnSpan; mergedColumn++)
                        cellBorders[new TableCellPosition(mergedRow, mergedColumn)] = cellBorder;
                }
            }
        }
        _tableCellBorders[block.Id] = cellBorders;
        UpdateTableCellVisuals(block);

        var tableScroll = new ScrollViewer
        {
            Content = tableGrid,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
            AllowAutoHide = false
        };
        var tableFrame = new Border
        {
            BorderThickness = new Thickness(1),
            Child = tableScroll
        };
        tableFrame.Bind(Border.BorderBrushProperty, tableFrame.GetResourceObservable("BorderSubtleBrush"));
        return new StackPanel
        {
            Spacing = 4,
            Children = { tableStructureRow, tableTextRow, tableFrame }
        };
    }

    /// @brief Creates a table alignment command button.
    private OnlyIconButton CreateTableAlignmentButton(
        string iconName,
        string tooltipKey,
        Action onClick,
        bool mirrorHorizontally = false)
    {
        var button = new OnlyIconButton(string.Empty, _state.T(tooltipKey))
        {
            Density = SidebarButtonDensity.Compact
        };
        var icon = AppIconService.CreateImage(iconName, 16);
        if (mirrorHorizontally)
        {
            icon.RenderTransformOrigin = new RelativePoint(0.5, 0.5, RelativeUnit.Relative);
            icon.RenderTransform = new ScaleTransform(-1, 1);
        }
        SetTableToolbarIcon(button, icon);
        button.Click += (_, _) => onClick();
        return button;
    }

    /// @brief Assigns an SVG icon to a table toolbar button.
    private static void SetTableToolbarIcon(OnlyIconButton button, SvgIconImage icon)
    {
        button.SetIconControl(icon);

        void ApplyTextTint()
        {
            if (Application.Current?.TryGetResource(
                    "TextPrimaryBrush",
                    button.ActualThemeVariant,
                    out var resource) == true &&
                resource is SolidColorBrush brush)
            {
                icon.SetIconTint(brush);
            }
        }

        button.PointerEntered += (_, _) => ApplyTextTint();
        button.PointerExited += (_, _) => ApplyTextTint();
        button.PointerPressed += (_, _) => ApplyTextTint();
        button.PointerReleased += (_, _) => ApplyTextTint();
        button.ActualThemeVariantChanged += (_, _) => ApplyTextTint();
        button.AttachedToVisualTree += (_, _) => ApplyTextTint();
        ApplyTextTint();
    }

    /// @brief Displays the palette used to set a selected cell's background color.
    private void ShowCellBackgroundPalette(NotebookBlock block)
    {
        if (!_tableSelections.TryGetValue(block.Id, out var selection) || selection.Count == 0)
            return;

        SmallModal? modal = null;
        var paletteGrid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,Auto,Auto"),
            RowDefinitions = new RowDefinitions("Auto,Auto,Auto"),
            HorizontalAlignment = HorizontalAlignment.Center,
            ColumnSpacing = 6,
            RowSpacing = 6
        };

        for (var i = 0; i < TableBackgroundColors.Length; i++)
        {
            var color = TableBackgroundColors[i];
            var swatch = new Border
            {
                Width = 48,
                Height = 48,
                CornerRadius = new CornerRadius(6),
                BorderThickness = new Thickness(2),
                Background = UiHelpers.ParseBrush(color.Hex),
                Cursor = new Cursor(StandardCursorType.Hand)
            };
            swatch.Bind(Border.BorderBrushProperty, swatch.GetResourceObservable("BorderSubtleBrush"));
            ToolTip.SetTip(swatch, _state.T(color.LabelKey));
            swatch.PointerPressed += (_, e) =>
            {
                e.Handled = true;
                SetSelectedCellBackground(block, color.Hex);
                modal?.Close();
            };

            Grid.SetRow(swatch, i / 3);
            Grid.SetColumn(swatch, i % 3);
            paletteGrid.Children.Add(swatch);
        }

        var body = new StackPanel
        {
            Spacing = 8,
            Children = { paletteGrid }
        };
        var cancelButton = new CancelButton(_state.T("btn_cancel"));
        cancelButton.Click += (_, _) => modal?.Close();
        var clearButton = new StandardButton(_state.T("notebook_color_reset"));
        clearButton.Click += (_, _) =>
        {
            SetSelectedCellBackground(block, null);
            modal?.Close();
        };

        modal = new SmallModal(
            _state.T("notebook_cell_background"),
            body,
            260,
            320,
            cancelButton,
            clearButton);
        _showSmallModal(modal);
    }

    /// @brief Filters table merges to those that fit the current table dimensions.
    private static List<NotebookTableMerge> GetValidTableMerges(
        NotebookBlock block,
        int rowCount,
        int columnCount)
    {
        var valid = new List<NotebookTableMerge>();
        foreach (var merge in block.TableMerges
                     .OrderBy(item => item.Row)
                     .ThenBy(item => item.Column))
        {
            if (merge.Row < 0 ||
                merge.Column < 0 ||
                merge.Row >= rowCount ||
                merge.Column >= columnCount ||
                merge.RowSpan < 1 ||
                merge.ColumnSpan < 1 ||
                merge.RowSpan == 1 && merge.ColumnSpan == 1 ||
                merge.RowSpan > rowCount - merge.Row ||
                merge.ColumnSpan > columnCount - merge.Column ||
                valid.Any(existing => MergesOverlap(existing, merge)))
            {
                continue;
            }

            valid.Add(merge);
        }

        return valid;
    }

    /// @brief Finds the merge region containing a table cell.
    private static NotebookTableMerge? FindTableMerge(
        IReadOnlyList<NotebookTableMerge> merges,
        int row,
        int column)
    {
        return merges.FirstOrDefault(merge =>
            row >= merge.Row &&
            row < merge.Row + merge.RowSpan &&
            column >= merge.Column &&
            column < merge.Column + merge.ColumnSpan);
    }

    /// @brief Determines whether two table merge regions overlap.
    private static bool MergesOverlap(NotebookTableMerge first, NotebookTableMerge second)
    {
        return first.Row < second.Row + second.RowSpan &&
               second.Row < first.Row + first.RowSpan &&
               first.Column < second.Column + second.ColumnSpan &&
               second.Column < first.Column + first.ColumnSpan;
    }

    /// @brief Gets the stored style for a table cell or an unpersisted default style.
    private static NotebookTableCellStyle GetTableCellStyle(NotebookBlock block, int row, int column)
    {
        return block.TableCellStyles.FirstOrDefault(style =>
                   style.Row == row && style.Column == column)
               ?? new NotebookTableCellStyle { Row = row, Column = column };
    }

    /// @brief Gets or adds the persisted style record for a table cell.
    private static NotebookTableCellStyle GetOrCreateTableCellStyle(
        NotebookBlock block,
        int row,
        int column)
    {
        var style = block.TableCellStyles.FirstOrDefault(cell =>
            cell.Row == row && cell.Column == column);
        if (style != null)
        {
            style.BoldRanges ??= new List<NotebookTableTextRange>();
            style.ItalicRanges ??= new List<NotebookTableTextRange>();
            return style;
        }

        style = new NotebookTableCellStyle { Row = row, Column = column };
        block.TableCellStyles.Add(style);
        style.BoldRanges ??= new List<NotebookTableTextRange>();
        style.ItalicRanges ??= new List<NotebookTableTextRange>();
        return style;
    }

    /// @brief Renders a cell's text with its configured bold and italic ranges.
    private static void RenderTableCellText(
        TextBlock textView,
        string text,
        NotebookTableCellStyle style,
        bool isHeader)
    {
        textView.Inlines = new InlineCollection();
        if (text.Length == 0)
            return;

        var boldRanges = style.BoldRanges ?? new List<NotebookTableTextRange>();
        var italicRanges = style.ItalicRanges ?? new List<NotebookTableTextRange>();
        var boundaries = new SortedSet<int> { 0, text.Length };
        AddRangeBoundaries(boundaries, boldRanges, text.Length);
        AddRangeBoundaries(boundaries, italicRanges, text.Length);
        var points = boundaries.ToArray();

        for (var i = 0; i < points.Length - 1; i++)
        {
            var start = points[i];
            var end = points[i + 1];
            if (end <= start)
                continue;

            var bold = isHeader || IsRangeFormatted(boldRanges, start, end);
            var italic = IsRangeFormatted(italicRanges, start, end);
            textView.Inlines.Add(new Run
            {
                Text = text[start..end],
                FontWeight = bold ? FontWeight.Bold : FontWeight.Normal,
                FontStyle = italic ? FontStyle.Italic : FontStyle.Normal
            });
        }
    }

    /// @brief Adds text-range boundaries needed to split formatted and unformatted segments.
    private static void AddRangeBoundaries(
        SortedSet<int> boundaries,
        IEnumerable<NotebookTableTextRange> ranges,
        int textLength)
    {
        foreach (var range in ranges)
        {
            var start = Math.Clamp(range.Start, 0, textLength);
            var end = (int)Math.Clamp((long)range.Start + range.Length, 0, textLength);
            if (end <= start)
                continue;
            boundaries.Add(start);
            boundaries.Add(end);
        }
    }

    /// @brief Shifts or trims formatting ranges after a text edit.
    private static void AdjustTextFormatRanges(
        List<NotebookTableTextRange> ranges,
        string oldText,
        string newText)
    {
        if (ranges.Count == 0 || string.Equals(oldText, newText, StringComparison.Ordinal))
            return;

        var prefix = 0;
        while (prefix < oldText.Length &&
               prefix < newText.Length &&
               oldText[prefix] == newText[prefix])
        {
            prefix++;
        }

        var suffix = 0;
        while (oldText.Length - suffix > prefix &&
               newText.Length - suffix > prefix &&
               oldText[oldText.Length - suffix - 1] == newText[newText.Length - suffix - 1])
        {
            suffix++;
        }

        var oldChangeEnd = oldText.Length - suffix;
        var newChangeEnd = newText.Length - suffix;
        var delta = newText.Length - oldText.Length;
        var adjusted = new List<NotebookTableTextRange>();

        foreach (var range in ranges)
        {
            var start = Math.Clamp(range.Start, 0, oldText.Length);
            var end = (int)Math.Clamp((long)range.Start + range.Length, 0, oldText.Length);
            if (end <= start)
                continue;

            if (end <= prefix)
            {
                adjusted.Add(new NotebookTableTextRange { Start = start, Length = end - start });
            }
            else if (start >= oldChangeEnd)
            {
                adjusted.Add(new NotebookTableTextRange
                {
                    Start = start + delta,
                    Length = end - start
                });
            }
            else if (start <= prefix && end >= oldChangeEnd)
            {
                adjusted.Add(new NotebookTableTextRange
                {
                    Start = start,
                    Length = end + delta - start
                });
            }
            else
            {
                if (start < prefix)
                {
                    adjusted.Add(new NotebookTableTextRange
                    {
                        Start = start,
                        Length = prefix - start
                    });
                }
                if (end > oldChangeEnd)
                {
                    adjusted.Add(new NotebookTableTextRange
                    {
                        Start = newChangeEnd,
                        Length = end + delta - newChangeEnd
                    });
                }
            }
        }

        ReplaceWithNormalizedRanges(ranges, adjusted);
    }

    /// @brief Checks whether the requested character range is covered by formatting ranges.
    private static bool IsRangeFormatted(
        List<NotebookTableTextRange> ranges,
        int start,
        int end)
    {
        var position = start;
        foreach (var range in ranges.OrderBy(item => item.Start))
        {
            var rangeEnd = range.Start + range.Length;
            if (rangeEnd <= position)
                continue;
            if (range.Start > position)
                return false;
            position = Math.Max(position, rangeEnd);
            if (position >= end)
                return true;
        }
        return false;
    }

    /// @brief Adds or removes formatting for a selected character range.
    private static void SetTextFormatRange(
        List<NotebookTableTextRange> ranges,
        int start,
        int end,
        bool isFormatted)
    {
        if (isFormatted)
        {
            ranges.Add(new NotebookTableTextRange { Start = start, Length = end - start });
            ReplaceWithNormalizedRanges(ranges, ranges.ToList());
            return;
        }

        var adjusted = new List<NotebookTableTextRange>();
        foreach (var range in ranges)
        {
            var rangeEnd = range.Start + range.Length;
            if (rangeEnd <= start || range.Start >= end)
            {
                adjusted.Add(range);
                continue;
            }

            if (range.Start < start)
            {
                adjusted.Add(new NotebookTableTextRange
                {
                    Start = range.Start,
                    Length = start - range.Start
                });
            }
            if (rangeEnd > end)
            {
                adjusted.Add(new NotebookTableTextRange
                {
                    Start = end,
                    Length = rangeEnd - end
                });
            }
        }
        ReplaceWithNormalizedRanges(ranges, adjusted);
    }

    /// @brief Replaces formatting ranges with their normalized, non-overlapping representation.
    private static void ReplaceWithNormalizedRanges(
        List<NotebookTableTextRange> target,
        List<NotebookTableTextRange> source)
    {
        var normalized = source
            .Where(range => range.Start >= 0 && range.Length > 0)
            .OrderBy(range => range.Start)
            .ToList();
        var merged = new List<NotebookTableTextRange>();
        foreach (var range in normalized)
        {
            if (merged.Count == 0)
            {
                merged.Add(new NotebookTableTextRange { Start = range.Start, Length = range.Length });
                continue;
            }

            var previous = merged[^1];
            var previousEnd = previous.Start + previous.Length;
            var currentEnd = range.Start + range.Length;
            if (range.Start <= previousEnd)
            {
                previous.Length = Math.Max(previousEnd, currentEnd) - previous.Start;
            }
            else
            {
                merged.Add(new NotebookTableTextRange { Start = range.Start, Length = range.Length });
            }
        }

        target.Clear();
        target.AddRange(merged);
    }

    /// @brief Captures the current text selection for a table-cell editor.
    private void CaptureTableTextSelection(
        NotebookBlock block,
        TableTextCellAddress address,
        TextBox editor)
    {
        _activeTextCell = address;
        var start = Math.Clamp(Math.Min(editor.SelectionStart, editor.SelectionEnd), 0, editor.Text?.Length ?? 0);
        var end = Math.Clamp(Math.Max(editor.SelectionStart, editor.SelectionEnd), 0, editor.Text?.Length ?? 0);
        if (end > start)
            _tableTextSelections[address] = new TableTextSelection(start, end);
        else if (editor.IsFocused)
            _tableTextSelections.Remove(address);

        UpdateTableSelectionActions(block);
    }

    /// @brief Saves the active table-cell text selection before focus changes.
    private void CaptureActiveTextSelection()
    {
        if (_activeTextCell is not { } address ||
            !_tableCellEditors.TryGetValue(address, out var editor) ||
            Data.Blocks.FirstOrDefault(block => block.Id == address.BlockId) is not { } block)
        {
            return;
        }

        CaptureTableTextSelection(block, address, editor);
    }

    /// @brief Toggles bold or italic formatting for the active text selection.
    private void ToggleSelectedTextFormat(NotebookBlock block, bool isBold)
    {
        if (_activeTextCell is not { } address ||
            address.BlockId != block.Id ||
            !_tableTextSelections.TryGetValue(address, out var selection))
        {
            return;
        }

        var text = block.TableRows[address.Row][address.Column];
        var start = Math.Clamp(selection.Start, 0, text.Length);
        var end = Math.Clamp(selection.End, 0, text.Length);
        if (end <= start)
            return;

        var style = GetOrCreateTableCellStyle(block, address.Row, address.Column);
        var ranges = isBold ? style.BoldRanges : style.ItalicRanges;
        var applyFormatting = !IsRangeFormatted(ranges, start, end);
        SetTextFormatRange(ranges, start, end, applyFormatting);
        RenderTableCellText(
            _tableCellTextViews[address],
            text,
            style,
            isHeader: address.Row == 0);

        if (_tableCellEditors.TryGetValue(address, out var editor))
            editor.IsVisible = false;
        _tableCellTextViews[address].IsVisible = true;
        SaveImmediately();
        UpdateTableSelectionActions(block);
    }

    /// @brief Converts a stored alignment name to an Avalonia text alignment.
    private static TextAlignment GetTextAlignment(string alignment)
    {
        return alignment switch
        {
            "Center" => TextAlignment.Center,
            "Right" => TextAlignment.Right,
            _ => TextAlignment.Left
        };
    }

    /// @brief Chooses a readable foreground color for a cell background.
    private static Color GetContrastingTextColor(Color background)
    {
        var brightness = (background.R * 299 + background.G * 587 + background.B * 114) / 1000;
        return brightness >= 150 ? Color.Parse("#0F0F0F") : Color.Parse("#FCFCFC");
    }

    /// @brief Computes cell border thickness while accounting for merged cells.
    private static Thickness GetNormalCellBorderThickness(
        int row,
        int column,
        int rowCount,
        int columnCount)
    {
        return new Thickness(
            0,
            0,
            column < columnCount - 1 ? 1 : 0,
            row < rowCount - 1 ? 1 : 0);
    }

    /// @brief Calculates rectangular bounds for a selected group of cells.
    private static TableSelectionRange? GetSelectionRange(IEnumerable<TableCellPosition> positions)
    {
        var cells = positions.ToList();
        if (cells.Count == 0)
            return null;

        return new TableSelectionRange(
            cells.Min(cell => cell.Row),
            cells.Max(cell => cell.Row),
            cells.Min(cell => cell.Column),
            cells.Max(cell => cell.Column));
    }

    /// @brief Determines whether selected cells form a complete rectangle.
    private static bool IsRectangularSelection(
        HashSet<TableCellPosition> selection,
        TableSelectionRange range)
    {
        return selection.Count == range.RowSpan * range.ColumnSpan;
    }

    /// @brief Checks whether a selection fully contains a merge region.
    private static bool ContainsMerge(TableSelectionRange range, NotebookTableMerge merge)
    {
        return merge.Row >= range.FirstRow &&
               merge.Column >= range.FirstColumn &&
               merge.Row + merge.RowSpan - 1 <= range.LastRow &&
               merge.Column + merge.ColumnSpan - 1 <= range.LastColumn;
    }

    /// @brief Checks whether a selection intersects a merge region.
    private static bool IntersectsMerge(TableSelectionRange range, NotebookTableMerge merge)
    {
        return range.FirstRow <= merge.Row + merge.RowSpan - 1 &&
               merge.Row <= range.LastRow &&
               range.FirstColumn <= merge.Column + merge.ColumnSpan - 1 &&
               merge.Column <= range.LastColumn;
    }

    /// @brief Selects a cell or extends the current selection from its anchor.
    private void SelectTableCells(NotebookBlock block, TableCellPosition clicked, bool extendSelection)
    {
        var rowCount = block.TableRows.Count;
        var columnCount = block.TableRows.Max(row => row.Count);
        var merges = GetValidTableMerges(block, rowCount, columnCount);
        var clickedMerge = FindTableMerge(merges, clicked.Row, clicked.Column);
        if (clickedMerge != null)
            clicked = new TableCellPosition(clickedMerge.Row, clickedMerge.Column);

        if (!extendSelection || !_tableSelectionAnchors.TryGetValue(block.Id, out var anchor))
        {
            anchor = clicked;
            _tableSelectionAnchors[block.Id] = anchor;
        }

        var range = new TableSelectionRange(
            Math.Min(anchor.Row, clicked.Row),
            Math.Max(anchor.Row, clicked.Row),
            Math.Min(anchor.Column, clicked.Column),
            Math.Max(anchor.Column, clicked.Column));

        for (var i = 0; i < merges.Count; i++)
        {
            var expanded = false;
            foreach (var merge in merges)
            {
                if (!IntersectsMerge(range, merge) || ContainsMerge(range, merge))
                    continue;

                range = new TableSelectionRange(
                    Math.Min(range.FirstRow, merge.Row),
                    Math.Max(range.LastRow, merge.Row + merge.RowSpan - 1),
                    Math.Min(range.FirstColumn, merge.Column),
                    Math.Max(range.LastColumn, merge.Column + merge.ColumnSpan - 1));
                expanded = true;
            }

            if (!expanded)
                break;
        }

        var selection = new HashSet<TableCellPosition>();
        for (var row = range.FirstRow; row <= range.LastRow; row++)
        {
            for (var column = range.FirstColumn; column <= range.LastColumn; column++)
                selection.Add(new TableCellPosition(row, column));
        }

        _tableSelections[block.Id] = selection;
        UpdateTableCellVisuals(block);
        UpdateTableSelectionActions(block);
    }

    /// @brief Refreshes cell borders and backgrounds to reflect selection and formatting.
    private void UpdateTableCellVisuals(NotebookBlock block)
    {
        if (!_tableCellBorders.TryGetValue(block.Id, out var cellBorders))
            return;

        _tableSelections.TryGetValue(block.Id, out var selection);
        var positionsByBorder = new Dictionary<Border, List<TableCellPosition>>();
        foreach (var (position, border) in cellBorders)
        {
            if (!positionsByBorder.TryGetValue(border, out var coveredPositions))
            {
                coveredPositions = new List<TableCellPosition>();
                positionsByBorder.Add(border, coveredPositions);
            }
            coveredPositions.Add(position);
        }

        foreach (var (border, coveredPositions) in positionsByBorder)
        {
            var stylePosition = coveredPositions
                .OrderBy(cell => cell.Row)
                .ThenBy(cell => cell.Column)
                .FirstOrDefault();
            var style = GetTableCellStyle(block, stylePosition.Row, stylePosition.Column);
            var isSelected = _editingTableBlocks.Contains(block.Id) &&
                             selection != null &&
                             coveredPositions.Any(selection.Contains);

            if (isSelected)
            {
                border.BorderBrush = AccentBorderBrush;
                border.BorderThickness = new Thickness(2);
            }
            else if (style.IsHighlighted)
            {
                border.Bind(Border.BorderBrushProperty, border.GetResourceObservable("TextPrimaryBrush"));
                border.BorderThickness = new Thickness(2);
            }
            else
            {
                border.Bind(Border.BorderBrushProperty, border.GetResourceObservable("BorderSubtleBrush"));
                border.BorderThickness = GetNormalCellBorderThickness(
                    stylePosition.Row,
                    stylePosition.Column,
                    block.TableRows.Count,
                    block.TableRows.Max(row => row.Count));
            }
        }
    }

    /// @brief Enables or disables table actions according to the current selection.
    private void UpdateTableSelectionActions(NotebookBlock block)
    {
        _tableSelections.TryGetValue(block.Id, out var selection);
        selection ??= new HashSet<TableCellPosition>();
        var range = GetSelectionRange(selection);
        var merges = GetValidTableMerges(
            block,
            block.TableRows.Count,
            block.TableRows.Max(row => row.Count));
        var selectedMerge = range == null
            ? null
            : merges.FirstOrDefault(merge =>
                merge.Row == range.Value.FirstRow &&
                merge.Column == range.Value.FirstColumn &&
                merge.Row + merge.RowSpan - 1 == range.Value.LastRow &&
                merge.Column + merge.ColumnSpan - 1 == range.Value.LastColumn);

        if (_tableMergeButtons.TryGetValue(block.Id, out var mergeButton))
        {
            mergeButton.Text = _state.T(selectedMerge == null
                ? "notebook_merge_cells"
                : "notebook_unmerge_cells");
            mergeButton.IsEnabled = range != null &&
                                    selection.Count > 1 &&
                                    IsRectangularSelection(selection, range.Value) &&
                                    (selectedMerge != null || CanMergeSelection(range.Value, merges));
        }

        if (_tableFormatButtons.TryGetValue(block.Id, out var formatButtons))
        {
            var hasSelection = selection.Count > 0;
            foreach (var button in formatButtons)
            {
                if (!ReferenceEquals(button, mergeButton))
                    button.IsEnabled = hasSelection;
            }
        }

        if (_tableTextFormatButtons.TryGetValue(block.Id, out var textFormatButtons))
        {
            var hasTextSelection =
                _activeTextCell is { } activeAddress &&
                activeAddress.BlockId == block.Id &&
                _tableTextSelections.TryGetValue(activeAddress, out var textSelection) &&
                textSelection.End > textSelection.Start;
            foreach (var button in textFormatButtons)
                button.IsEnabled = hasTextSelection;
        }

        if (_tableWidthInputs.TryGetValue(block.Id, out var widthInput))
        {
            var firstColumn = range == null
                ? -1
                : range.Value.FirstColumn;
            widthInput.IsEnabled = firstColumn >= 0;
            _tableWidthUpdating.Add(block.Id);
            if (firstColumn >= 0 &&
                block.TableColumnWidths.Count > firstColumn)
            {
                var width = block.TableColumnWidths[firstColumn];
                widthInput.Value = width >= 5 ? (decimal)width : null;
            }
            else
            {
                widthInput.Value = null;
            }
            _tableWidthUpdating.Remove(block.Id);
        }
        if (_tableWidthButtons.TryGetValue(block.Id, out var widthButtons))
        {
            foreach (var button in widthButtons)
                button.IsEnabled = range != null;
        }
    }

    /// @brief Determines whether a selection can be merged without conflicting with existing merges.
    private static bool CanMergeSelection(TableSelectionRange range, List<NotebookTableMerge> merges)
    {
        return !merges.Any(merge => IntersectsMerge(range, merge) && !ContainsMerge(range, merge));
    }

    /// @brief Merges a rectangular selection or removes the merge containing the selection.
    private void ToggleTableMerge(NotebookBlock block)
    {
        if (!_tableSelections.TryGetValue(block.Id, out var selection) ||
            selection.Count < 2 ||
            GetSelectionRange(selection) is not { } range ||
            !IsRectangularSelection(selection, range))
        {
            return;
        }

        var merges = GetValidTableMerges(
            block,
            block.TableRows.Count,
            block.TableRows.Max(row => row.Count));
        var existing = merges.FirstOrDefault(merge =>
            merge.Row == range.FirstRow &&
            merge.Column == range.FirstColumn &&
            merge.Row + merge.RowSpan - 1 == range.LastRow &&
            merge.Column + merge.ColumnSpan - 1 == range.LastColumn);

        if (existing != null)
        {
            block.TableMerges.Remove(existing);
        }
        else
        {
            if (!CanMergeSelection(range, merges))
                return;

            block.TableMerges.RemoveAll(merge => ContainsMerge(range, merge));
            block.TableMerges.Add(new NotebookTableMerge
            {
                Row = range.FirstRow,
                Column = range.FirstColumn,
                RowSpan = range.RowSpan,
                ColumnSpan = range.ColumnSpan
            });
        }

        SaveImmediately();
        Rebuild();
    }

    /// @brief Toggles highlight state for the selected table cells.
    private void ToggleTableHighlight(NotebookBlock block)
    {
        if (!_tableSelections.TryGetValue(block.Id, out var selection) || selection.Count == 0)
            return;

        var shouldHighlight = selection.Any(position =>
            !GetTableCellStyle(block, position.Row, position.Column).IsHighlighted);
        foreach (var position in selection)
        {
            GetOrCreateTableCellStyle(block, position.Row, position.Column).IsHighlighted = shouldHighlight;
        }

        SaveImmediately();
        Rebuild();
    }

    /// @brief Applies a background color to selected table cells.
    private void SetSelectedCellBackground(NotebookBlock block, string? colorHex)
    {
        if (!_tableSelections.TryGetValue(block.Id, out var selection) || selection.Count == 0)
            return;

        foreach (var position in selection)
            GetOrCreateTableCellStyle(block, position.Row, position.Column).BackgroundColor = colorHex;

        SaveImmediately();
        Rebuild();
    }

    /// @brief Applies horizontal text alignment to selected table cells.
    private void SetSelectedCellAlignment(NotebookBlock block, string alignment)
    {
        if (!_tableSelections.TryGetValue(block.Id, out var selection) || selection.Count == 0)
            return;

        foreach (var position in selection)
        {
            GetOrCreateTableCellStyle(block, position.Row, position.Column).HorizontalAlignment = alignment;
        }

        SaveImmediately();
        Rebuild();
    }

    /// @brief Removes trailing empty rows while preserving the minimum table size.
    private static void TrimTableRows(NotebookBlock block)
    {
        var rowCount = block.TableRows.Count;
        block.TableCellStyles.RemoveAll(style => style.Row >= rowCount);
        foreach (var merge in block.TableMerges)
        {
            if (merge.Row >= rowCount)
                merge.RowSpan = 0;
            else if (merge.Row + merge.RowSpan > rowCount)
                merge.RowSpan = rowCount - merge.Row;
        }
        block.TableMerges.RemoveAll(merge =>
            merge.RowSpan <= 0 || merge.RowSpan == 1 && merge.ColumnSpan == 1);
    }

    /// @brief Removes data and formatting associated with columns beyond the new width.
    private static void TrimTableColumns(NotebookBlock block, int columnCount)
    {
        block.TableCellStyles.RemoveAll(style => style.Column >= columnCount);
        foreach (var merge in block.TableMerges)
        {
            if (merge.Column >= columnCount)
                merge.ColumnSpan = 0;
            else if (merge.Column + merge.ColumnSpan > columnCount)
                merge.ColumnSpan = columnCount - merge.Column;
        }
        block.TableMerges.RemoveAll(merge =>
            merge.ColumnSpan <= 0 || merge.RowSpan == 1 && merge.ColumnSpan == 1);
    }

    /// @brief Removes selection and editor state that no longer maps to existing table cells.
    private void PruneTableSelection(NotebookBlock block)
    {
        if (!_tableSelections.TryGetValue(block.Id, out var selection))
            return;

        var rowCount = block.TableRows.Count;
        var columnCount = block.TableRows.Max(row => row.Count);
        selection.RemoveWhere(position =>
            position.Row >= rowCount || position.Column >= columnCount);
        if (selection.Count == 0)
        {
            _tableSelections.Remove(block.Id);
            _tableSelectionAnchors.Remove(block.Id);
            return;
        }

        if (!_tableSelectionAnchors.TryGetValue(block.Id, out var anchor) ||
            anchor.Row >= rowCount ||
            anchor.Column >= columnCount)
        {
            _tableSelectionAnchors[block.Id] = selection
                .OrderBy(position => position.Row)
                .ThenBy(position => position.Column)
                .First();
        }
    }

    /// @brief Clears cell selection, formatting, and editor state for one block.
    private void ClearTableInteractionState(string blockId)
    {
        _tableSelections.Remove(blockId);
        _tableSelectionAnchors.Remove(blockId);
        _tableCellBorders.Remove(blockId);
        _tableMergeButtons.Remove(blockId);
        _tableFormatButtons.Remove(blockId);
        _tableTextFormatButtons.Remove(blockId);
        _tableWidthInputs.Remove(blockId);
        _tableWidthButtons.Remove(blockId);
        _tableWidthUpdating.Remove(blockId);
        _tableCellEditors.Keys
            .Where(address => address.BlockId == blockId)
            .ToList()
            .ForEach(address => _tableCellEditors.Remove(address));
        _tableCellTextViews.Keys
            .Where(address => address.BlockId == blockId)
            .ToList()
            .ForEach(address => _tableCellTextViews.Remove(address));
        _tableTextSelections.Keys
            .Where(address => address.BlockId == blockId)
            .ToList()
            .ForEach(address => _tableTextSelections.Remove(address));
        if (_activeTextCell?.BlockId == blockId)
            _activeTextCell = null;
    }

    /// @brief Clears all table selection, formatting, and editor state.
    private void ClearTableInteractionState()
    {
        _tableSelections.Clear();
        _tableSelectionAnchors.Clear();
        _tableCellBorders.Clear();
        _tableMergeButtons.Clear();
        _tableFormatButtons.Clear();
        _tableTextFormatButtons.Clear();
        _tableWidthInputs.Clear();
        _tableWidthButtons.Clear();
        _tableWidthUpdating.Clear();
        _tableCellEditors.Clear();
        _tableCellTextViews.Clear();
        _tableTextSelections.Clear();
        _activeTextCell = null;
    }

    /// @brief Marks notebook data as modified and starts the debounced save timer.
    private void QueueSave()
    {
        if (_disposed)
            return;

        _hasPendingChanges = true;
        _saveTimer.Stop();
        _saveTimer.Start();
    }

    /// @brief Flushes pending notebook changes when the debounce timer expires.
    private void OnSaveTimerTick(object? sender, EventArgs e)
    {
        _saveTimer.Stop();
        if (_disposed)
            return;

        if (FlushPendingSave() && !_isActive)
            _loadedData = null;
    }

    /// @brief Persists pending notebook content and clears the pending state on success.
    /// @return True when no save was needed or persistence succeeded.
    private bool FlushPendingSave()
    {
        _saveTimer.Stop();
        if (!_hasPendingChanges)
            return true;

        if (!_state.SaveNotebook(Data))
            return false;

        _hasPendingChanges = false;
        return true;
    }

    /// @brief Stops the debounce timer and immediately persists notebook changes.
    private void SaveImmediately()
    {
        _saveTimer.Stop();
        _hasPendingChanges = true;
        FlushPendingSave();
    }

    /// @brief Disposes all drag registrations owned by notebook blocks.
    private void DisposeDragSources()
    {
        foreach (var dragSource in _dragSources)
            dragSource.Dispose();
        _dragSources.Clear();
    }
}
