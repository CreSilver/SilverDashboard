using System;
using System.Collections.Generic;
using System.Linq;
using AppLib.Buttons;
using AppLib.ContextMenus;
using AppLib.DragAndDrop;
using AppLib.Modals;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using SilverDashboard.Core;
using SilverDashboard.Models;
using SilverDashboard.Services;
using SilverDashboard.Views;

namespace SilverDashboard.ViewModels;

/// @brief Builds and manages primary navigation and notebook entries in the application sidebar.
public class SidebarModel : IViewModel, IDisposable
{
    private const string NotebookDragDataKey = "silverdashboard-notebook-id";
    private const double ExpandedWidth = 228;
    private const double CompactWidth = 56;

    private readonly AppState _state;
    private readonly DragDropPreview _dragDropPreview;
    private readonly Func<IWorkspaceContent, bool> _onSelectContent;
    private readonly Action _onOpenSettings;
    private readonly Action<SmallModal> _showSmallModal;

    private readonly Border _container;
    private readonly StackPanel _primarySection;
    private readonly StackPanel _notebookSection;
    private readonly TextBlock _appTitleBlock;
    private readonly TextBlock _versionBlock;
    private readonly OnlyIconButton _collapseBtn;
    private readonly OnlyIconButton _settingsBtn;

    private readonly List<IconTextButton> _primaryButtons = new();
    private readonly Dictionary<string, IconTextButton> _notebookButtons = new();
    private readonly Dictionary<string, Grid> _notebookRows = new();
    private readonly List<DragDropSource> _notebookDragSources = new();

    private readonly LaunchDash _launchDash;
    private readonly QuickRunner _quickRunner;
    private readonly TodoDash _todoDash;
    private readonly Dictionary<string, Notebook> _notebooks = new();

    private string _activeId = "launch_dash";
    private bool _isCompact;
    private bool _disposed;

    public Control View => _container;

    /// @brief Creates the sidebar and subscribes to application and settings notifications.
    /// @param state Shared application state.
    /// @param launchDash Primary dashboard content.
    /// @param quickRunner Quick-launch content.
    /// @param todoDash To-do content.
    /// @param onSelectContent Callback that activates workspace content.
    /// @param onOpenSettings Callback that opens settings.
    /// @param showSmallModal Callback that displays a small modal.
    /// @param dragDropPreview Preview manager shared by notebook drag operations.
    public SidebarModel(
        AppState state,
        LaunchDash launchDash,
        QuickRunner quickRunner,
        TodoDash todoDash,
        Func<IWorkspaceContent, bool> onSelectContent,
        Action onOpenSettings,
        Action<SmallModal> showSmallModal,
        DragDropPreview dragDropPreview)
    {
        _state = state;
        _dragDropPreview = dragDropPreview;
        _launchDash = launchDash;
        _quickRunner = quickRunner;
        _todoDash = todoDash;
        _onSelectContent = onSelectContent;
        _onOpenSettings = onOpenSettings;
        _showSmallModal = showSmallModal;

        _appTitleBlock = new TextBlock
        {
            Text = AppInfo.AppName,
            FontSize = 18,
            FontWeight = FontWeight.SemiBold,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(4, 0, 0, 0),
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        _appTitleBlock.Bind(TextBlock.ForegroundProperty, _appTitleBlock.GetResourceObservable("AccentBrush"));

        _collapseBtn = new OnlyIconButton(string.Empty, _state.T("sidebar_collapse"))
        {
            Density = SidebarButtonDensity.Compact
        };
        _collapseBtn.SetIconControl(AppIconService.CreateImage("arrow_up", 16, 270));
        _collapseBtn.Click += (_, _) => ToggleCompact();

        var topRow = new DockPanel
        {
            LastChildFill = false,
            Margin = new Thickness(0, 0, 0, 16)
        };

        DockPanel.SetDock(_appTitleBlock, Dock.Left);
        DockPanel.SetDock(_collapseBtn, Dock.Right);
        topRow.Children.Add(_appTitleBlock);
        topRow.Children.Add(_collapseBtn);

        _primarySection = new StackPanel { Spacing = 4 };
        _notebookSection = new StackPanel { Spacing = 4 };

        var sectionDivider = new Border
        {
            Height = 2,
            Margin = new Thickness(2, 10)
        };
        sectionDivider.Bind(Border.BackgroundProperty, sectionDivider.GetResourceObservable("BorderSubtleBrush"));

        var funcContent = new StackPanel
        {
            Spacing = 2,
            Children = { _primarySection, sectionDivider, _notebookSection }
        };

        var funcScroll = new ScrollViewer
        {
            Content = funcContent,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto
        };

        _settingsBtn = new OnlyIconButton(string.Empty, _state.T("sidebar_settings"))
        {
            Density = SidebarButtonDensity.Classic
        };
        _settingsBtn.SetIconControl(AppIconService.CreateImage("setting", 20));
        _settingsBtn.Click += (_, _) => _onOpenSettings();

        _versionBlock = new TextBlock
        {
            Text = $"v{AppInfo.AppVersion}",
            FontSize = 11,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Right
        };
        _versionBlock.Bind(TextBlock.ForegroundProperty, _versionBlock.GetResourceObservable("TextSecondaryBrush"));

        var bottomRow = new DockPanel
        {
            LastChildFill = false,
            Margin = new Thickness(0, 8, 0, 0)
        };
        DockPanel.SetDock(_settingsBtn, Dock.Left);
        DockPanel.SetDock(_versionBlock, Dock.Right);
        bottomRow.Children.Add(_settingsBtn);
        bottomRow.Children.Add(_versionBlock);

        var rootGrid = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,*,Auto")
        };
        Grid.SetRow(topRow, 0);
        Grid.SetRow(funcScroll, 1);
        Grid.SetRow(bottomRow, 2);
        rootGrid.Children.Add(topRow);
        rootGrid.Children.Add(funcScroll);
        rootGrid.Children.Add(bottomRow);

        _container = new Border
        {
            Width = ExpandedWidth,
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(8),
            Child = rootGrid,
            Transitions = new Transitions
            {
                new DoubleTransition { Property = Layoutable.WidthProperty, Duration = TimeSpan.FromMilliseconds(150) }
            }
        };
        _container.Bind(Border.BackgroundProperty, _container.GetResourceObservable("BgCanvasBrush"));

        _state.NotebooksChanged += OnNotebooksChanged;
        _state.RequestNavigate += OnRequestNavigate;
        Setting.ThemeChanged += OnThemeChanged;
        Setting.SettingsSaved += OnSettingsSaved;
    }

    /// @brief Builds primary navigation and notebook rows, then selects the dashboard.
    public void Initialize()
    {
        if (_disposed)
            return;

        BuildPrimarySection();
        RebuildNotebooks();
        SelectContent(_launchDash);
    }

    /// @brief Unsubscribes events and disposes content, drag sources, and visual controls.
    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        _state.NotebooksChanged -= OnNotebooksChanged;
        _state.RequestNavigate -= OnRequestNavigate;
        Setting.ThemeChanged -= OnThemeChanged;
        Setting.SettingsSaved -= OnSettingsSaved;

        DisposeNotebookDragSources();
        foreach (var notebook in _notebooks.Values)
            notebook.Dispose();
        _notebooks.Clear();

        _launchDash.Dispose();
        _quickRunner.Dispose();
        _todoDash.Dispose();
        _primaryButtons.Clear();
        _notebookButtons.Clear();
        _notebookRows.Clear();
        _primarySection.Children.Clear();
        _notebookSection.Children.Clear();
        _container.Child = null;
    }

    /// @brief Rebuilds notebook navigation after catalog changes.
    private void OnNotebooksChanged(object? sender, EventArgs e) => RebuildNotebooks();

    /// @brief Navigates to the requested workspace item.
    private void OnRequestNavigate(object? sender, string id) => NavigateById(id);

    /// @brief Refreshes primary navigation accents after the theme changes.
    private void OnThemeChanged(object? sender, EventArgs e)
    {
        UpdatePrimaryAccentBorders();
        foreach (var button in _primaryButtons)
            button.RefreshVisualState();
    }

    /// @brief Refreshes button styling and notebook metadata after settings are saved.
    private void OnSettingsSaved(object? sender, EventArgs e)
    {
        foreach (var button in _primaryButtons)
            button.RefreshVisualState();
        RebuildNotebooks();
        if (_notebooks.TryGetValue(_activeId, out var activeNotebook))
            activeNotebook.RefreshMetadata();
    }

    /// @brief Creates navigation buttons for the dashboard, quick runner, and to-do view.
    private void BuildPrimarySection()
    {
        _primarySection.Children.Clear();
        _primaryButtons.Clear();

        void AddPrimary(IWorkspaceContent content)
        {
            var btn = new IconTextButton(content.Icon, content.Title)
            {
                AccentBorderBrush = Setting.GetAccentBrush(),
                AlwaysShowAccentBorder = false,
                IsCompactMode = _isCompact,
                Tag = content.Id
            };
            if (content.Id == _launchDash.Id)
            {
                btn.SetIconControl(AppIconService.CreateImageFromAssetUri(
                    "avares://SilverDashboard/Assets/icons/dash/monochrome/house.svg",
                    20));
            }
            else if (content.Id == _quickRunner.Id)
                btn.SetIconControl(AppIconService.CreateImage("play", 20));
            else if (content.Id == _todoDash.Id)
                btn.SetIconControl(AppIconService.CreateImage("checkmark", 20));
            btn.Click += (_, _) => SelectContent(content);
            _primaryButtons.Add(btn);
            _primarySection.Children.Add(btn);
        }

        AddPrimary(_launchDash);
        AddPrimary(_quickRunner);
        AddPrimary(_todoDash);
        UpdateActiveStates();
    }

    /// @brief Reconciles notebook view models and rebuilds their sidebar rows and drag behavior.
    private void RebuildNotebooks()
    {
        DisposeNotebookDragSources();
        _notebookSection.Children.Clear();
        _notebookButtons.Clear();
        _notebookRows.Clear();

        // First item below separator: Add New Notebook button
        var addNotebookBtn = new IconTextButton("＋", _state.T("sidebar_add_notebook"))
        {
            IsCompactMode = _isCompact,
            IsEnabled = _state.NotebookCatalogLoaded
        };
        var addNotebookButtonContainer = new Grid
        {
            HorizontalAlignment = _isCompact ? HorizontalAlignment.Center : HorizontalAlignment.Stretch,
            Width = _isCompact ? 36 : double.NaN,
            Children = { addNotebookBtn }
        };
        var dashedBorder = new Rectangle
        {
            Fill = Brushes.Transparent,
            StrokeThickness = 1,
            StrokeDashArray = new Avalonia.Collections.AvaloniaList<double> { 4, 3 },
            RadiusX = 4,
            RadiusY = 4,
            Margin = new Thickness(1),
            IsHitTestVisible = false
        };
        dashedBorder.Bind(Shape.StrokeProperty, dashedBorder.GetResourceObservable("ThemeAccentBrush"));
        addNotebookButtonContainer.Children.Add(dashedBorder);
        addNotebookBtn.Click += (_, _) =>
        {
            _showSmallModal(NotebookConfigModalContent.Create(_state, null, data =>
            {
                _state.AddNotebook(data);
            }));
        };
        _notebookSection.Children.Add(addNotebookButtonContainer);

        // Sync Notebook instances with AppState.Notebooks
        var validIds = new HashSet<string>();
        for (var i = 0; i < _state.Notebooks.Count; i++)
        {
            var data = _state.Notebooks[i];
            validIds.Add(data.Id);
            var icon = NotebookIconService.NormalizeIconName(data.Icon);
            var accentBrush = UiHelpers.ParseBrush(data.ColorHex);

            var btn = new IconTextButton(icon, data.Name)
            {
                AccentBorderBrush = accentBrush,
                AlwaysShowAccentBorder = false,
                IsCompactMode = _isCompact,
                Tag = data.Id
            };
            btn.SetIconControl(new Avalonia.Controls.Image
            {
                Source = NotebookIconService.GetBitmap(icon),
                Stretch = Stretch.Uniform
            });
            btn.Click += (_, _) => SelectContent(GetOrCreateNotebook(data));

            var notebookRow = new Grid
            {
                Children = { btn }
            };
            DragDrop.SetAllowDrop(notebookRow, true);
            notebookRow.AddHandler(DragDrop.DragOverEvent, (_, e) =>
            {
                var payload = e.DataTransfer.TryGetValue(DataFormat.Text);
                if (payload?.StartsWith(NotebookDragDataKey + ":", StringComparison.Ordinal) == true)
                {
                    var sourceId = payload[(NotebookDragDataKey.Length + 1)..];
                    PreviewNotebookRow(
                        sourceId,
                        data.Id,
                        e.GetPosition(notebookRow).Y > notebookRow.Bounds.Height / 2);
                    e.DragEffects = DragDropEffects.Move;
                    e.Handled = true;
                }
            }, RoutingStrategies.Bubble, handledEventsToo: true);
            notebookRow.AddHandler(DragDrop.DropEvent, (_, e) =>
            {
                var payload = e.DataTransfer.TryGetValue(DataFormat.Text);
                if (payload?.StartsWith(NotebookDragDataKey + ":", StringComparison.Ordinal) == true)
                {
                    var sourceId = payload[(NotebookDragDataKey.Length + 1)..];
                    var visibleOrder = _notebookRows
                        .OrderBy(pair => _notebookSection.Children.IndexOf(pair.Value))
                        .Select(pair => pair.Key)
                        .ToList();
                    if (sourceId != data.Id &&
                        visibleOrder.SequenceEqual(_state.Notebooks.Select(notebook => notebook.Id), StringComparer.Ordinal))
                    {
                        visibleOrder.Remove(sourceId);
                        var targetIndex = visibleOrder.IndexOf(data.Id);
                        if (targetIndex >= 0)
                        {
                            var insertAfter = e.GetPosition(notebookRow).Y > notebookRow.Bounds.Height / 2;
                            visibleOrder.Insert(targetIndex + (insertAfter ? 1 : 0), sourceId);
                        }
                    }

                    if (sourceId != data.Id)
                        _state.SetNotebookOrder(visibleOrder);
                    e.Handled = true;
                }
            }, RoutingStrategies.Bubble, handledEventsToo: true);
            _notebookDragSources.Add(DragDropSource.Attach(
                btn,
                () =>
                {
                    var transfer = new DataTransfer();
                    transfer.Add(DataTransferItem.Create(
                        DataFormat.Text,
                        $"{NotebookDragDataKey}:{data.Id}"));
                    return transfer;
                },
                DragDropEffects.Move,
                DragDropActivationMode.DragGesture,
                preview: _dragDropPreview,
                onCompleted: effects =>
                {
                    if ((effects & DragDropEffects.Move) == 0)
                        return;

                    var completedOrder = _notebookRows
                        .OrderBy(pair => _notebookSection.Children.IndexOf(pair.Value))
                        .Select(pair => pair.Key)
                        .ToList();
                    if (!completedOrder.SequenceEqual(
                            _state.Notebooks.Select(notebook => notebook.Id),
                            StringComparer.Ordinal))
                        _state.SetNotebookOrder(completedOrder);
                }));

            // Right-click custom context menu (no icons!)
            var ctx = new RightClickContext();
            ctx.AddItem(_state.T("ctx_edit_notebook"), () =>
            {
                if (!FlushNotebookIfLoaded(data.Id))
                    return;

                _showSmallModal(NotebookConfigModalContent.Create(_state, data, updated =>
                {
                    if (_state.UpdateNotebookMetadata(updated) &&
                        _notebooks.TryGetValue(data.Id, out var activeNotebook))
                    {
                        activeNotebook.RefreshMetadata();
                    }
                }));
            });
            ctx.AddItem(_state.T("ctx_duplicate_notebook"), () =>
            {
                if (!FlushNotebookIfLoaded(data.Id))
                    return;

                _state.DuplicateNotebook(data);
            });
            ctx.AddItem(_state.T("ctx_export_notebook"), async () =>
            {
                if (!FlushNotebookIfLoaded(data.Id))
                    return;

                var exported = await BackupService.ExportNotebookAsync(_state, data, TopLevel.GetTopLevel(btn));
                if (exported)
                {
                    _showSmallModal(SmallModal.CreateInfo(
                        _state.T("backup_export_title"),
                        string.Format(_state.T("backup_export_success"), data.Name),
                        _state.T("btn_ok")));
                }
            });
            ctx.AddSeparator();
            ctx.AddItem(_state.T("ctx_delete_notebook"), () =>
            {
                _showSmallModal(SmallModal.CreateConfirm(
                    _state.T("notebook_delete_confirm_title"),
                    string.Format(_state.T("notebook_delete_confirm_msg"), data.Name),
                    _state.T("btn_delete"),
                    _state.T("btn_cancel"),
                    () =>
                    {
                        if (FlushNotebookIfLoaded(data.Id))
                            _state.RemoveNotebook(data);
                    }));
            }, isDestructive: true);
            ctx.Attach(btn);

            _notebookButtons[data.Id] = btn;

            if (!_isCompact)
            {
                btn.Padding = new Thickness(10, 6, 40, 6);
                var optionsButton = new OnlyIconButton(string.Empty, _state.T("sidebar_notebook_options"))
                {
                    Density = SidebarButtonDensity.Compact,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 0, 4, 0)
                };
                DragDrop.SetAllowDrop(optionsButton, true);
                optionsButton.SetIconControl(AppIconService.CreateImage("context_vertical", 16));
                optionsButton.Click += (_, e) =>
                {
                    e.Handled = true;
                    ctx.ShowAt(optionsButton);
                };
                notebookRow.Children.Add(optionsButton);
            }

            _notebookRows[data.Id] = notebookRow;
            _notebookSection.Children.Add(notebookRow);
        }

        // Prune deleted notebooks
        foreach (var key in new List<string>(_notebooks.Keys))
        {
            if (!validIds.Contains(key))
            {
                _notebooks[key].Dispose();
                _notebooks.Remove(key);
            }
        }

        UpdateActiveStates();
        if (_activeId != _launchDash.Id &&
            _activeId != _quickRunner.Id &&
            _activeId != _todoDash.Id &&
            !validIds.Contains(_activeId))
        {
            SelectContent(_launchDash);
        }
    }

    /// @brief Toggles between expanded and compact sidebar layouts.
    private void ToggleCompact()
    {
        _isCompact = !_isCompact;
        _container.Width = _isCompact ? CompactWidth : ExpandedWidth;
        _appTitleBlock.IsVisible = !_isCompact;
        _versionBlock.IsVisible = !_isCompact;
        _collapseBtn.SetIconControl(AppIconService.CreateImage("arrow_up", 16, _isCompact ? 90 : 270));
        _collapseBtn.Text = _isCompact ? _state.T("sidebar_expand") : _state.T("sidebar_collapse");
        DockPanel.SetDock(_collapseBtn, _isCompact ? Dock.Left : Dock.Right);
        _collapseBtn.Margin = _isCompact ? new Thickness(6, 0, 0, 0) : new Thickness(0);

        foreach (var btn in _primaryButtons)
            btn.IsCompactMode = _isCompact;

        RebuildNotebooks();
    }

    /// @brief Applies the configured accent brush to all primary navigation buttons.
    private void UpdatePrimaryAccentBorders()
    {
        var accent = Setting.GetAccentBrush();
        foreach (var btn in _primaryButtons)
            btn.AccentBorderBrush = accent;
    }

    /// @brief Activates content when the workspace permits the current view to deactivate.
    /// @param content Workspace content to select.
    private void SelectContent(IWorkspaceContent content)
    {
        var previousId = _activeId;
        if (!_onSelectContent(content))
            return;

        if (previousId != content.Id && _notebooks.TryGetValue(previousId, out var previousNotebook))
        {
            previousNotebook.Dispose();
            _notebooks.Remove(previousId);
        }

        _activeId = content.Id;
        UpdateActiveStates();
    }

    /// @brief Returns an existing notebook view model or creates one on demand.
    private Notebook GetOrCreateNotebook(NotebookData data)
    {
        if (!_notebooks.TryGetValue(data.Id, out var nb))
        {
            nb = new Notebook(_state, data, _dragDropPreview, _showSmallModal);
            _notebooks[data.Id] = nb;
        }

        return nb;
    }

    /// @brief Flushes pending edits only if the notebook view model is currently loaded.
    private bool FlushNotebookIfLoaded(string notebookId) =>
        !_notebooks.TryGetValue(notebookId, out var nb) || nb.FlushChanges();

    /// @brief Disposes all notebook drag registrations and clears their list.
    private void DisposeNotebookDragSources()
    {
        foreach (var dragSource in _notebookDragSources)
            dragSource.Dispose();
        _notebookDragSources.Clear();
    }

    /// @brief Repositions a notebook row temporarily to preview its drop order.
    /// @param sourceId Identifier of the row being dragged.
    /// @param targetId Identifier of the target row.
    /// @param insertAfter Whether to position the source after the target.
    private void PreviewNotebookRow(string sourceId, string targetId, bool insertAfter)
    {
        if (!_notebookRows.TryGetValue(sourceId, out var sourceRow) ||
            !_notebookRows.TryGetValue(targetId, out var targetRow) ||
            sourceRow == targetRow ||
            !_notebookSection.Children.Contains(sourceRow))
            return;

        var oldIndex = _notebookSection.Children.IndexOf(sourceRow);
        var currentTargetIndex = _notebookSection.Children.IndexOf(targetRow);
        if ((!insertAfter && oldIndex + 1 == currentTargetIndex) ||
            (insertAfter && oldIndex == currentTargetIndex + 1))
            return;

        _notebookSection.Children.Remove(sourceRow);
        var targetIndex = _notebookSection.Children.IndexOf(targetRow);
        if (targetIndex < 0)
        {
            _notebookSection.Children.Insert(oldIndex, sourceRow);
            return;
        }

        _notebookSection.Children.Insert(targetIndex + (insertAfter ? 1 : 0), sourceRow);
    }

    /// @brief Resolves a workspace identifier and selects the matching content.
    /// @param id Workspace content identifier.
    private void NavigateById(string id)
    {
        if (id == _launchDash.Id) SelectContent(_launchDash);
        else if (id == _quickRunner.Id) SelectContent(_quickRunner);
        else if (id == _todoDash.Id) SelectContent(_todoDash);
        else
        {
            var metadata = _state.Notebooks.FirstOrDefault(n => n.Id == id);
            if (metadata != null)
                SelectContent(GetOrCreateNotebook(metadata));
        }
    }

    /// @brief Synchronizes active styling with the currently selected workspace item.
    private void UpdateActiveStates()
    {
        foreach (var btn in _primaryButtons)
            btn.IsActive = (btn.Tag as string) == _activeId;

        foreach (var (id, btn) in _notebookButtons)
            btn.IsActive = id == _activeId;
    }
}
