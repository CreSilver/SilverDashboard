using System;
using System.Threading;
using System.Threading.Tasks;
using AppLib.DragAndDrop;
using AppLib.Localization;
using AppLib.Modals;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using SilverDashboard.Core;
using SilverDashboard.Services;
using SilverDashboard.ViewModels;
using SilverDashboard.Views;

namespace SilverDashboard;

/// @brief Hosts the dashboard workspace, navigation, modals, alerts, and custom window controls.
public partial class MainWindow : Window
{
    private static int _memoryCleanupRunning;

    private readonly AppState _state;
    private readonly SidebarModel _sidebar;
    private readonly WorkspaceModel _workspace;
    private readonly DragDropPreview _dragDropPreview;
    private readonly DispatcherTimer _idleCleanupTimer;
    private Alerts? _activeAlert;
    private SmallModal? _activeSmallModal;
    private FullScreenModal? _activeFullScreenModal;

    private bool _minHovered;
    private bool _maxHovered;
    private bool _closeHovered;

    /// @brief Initializes application state, workspace views, localization, and window interaction handlers.
    public MainWindow()
    {
        InitializeComponent();

        _dragDropPreview = new DragDropPreview(DragPreviewLayer);
        DragDrop.SetAllowDrop(RootOverlayGrid, true);
        RootOverlayGrid.AddHandler(
            DragDrop.DragOverEvent,
            OnDragOver,
            RoutingStrategies.Bubble,
            handledEventsToo: true);

        _idleCleanupTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(3) };
        _idleCleanupTimer.Tick += OnIdleCleanupTimerTick;
        AddHandler(InputElement.PointerPressedEvent, OnPointerActivity, RoutingStrategies.Tunnel, handledEventsToo: true);
        AddHandler(InputElement.PointerMovedEvent, OnPointerActivity, RoutingStrategies.Tunnel, handledEventsToo: true);
        AddHandler(InputElement.PointerWheelChangedEvent, OnPointerActivity, RoutingStrategies.Tunnel, handledEventsToo: true);
        AddHandler(InputElement.KeyDownEvent, OnKeyActivity, RoutingStrategies.Tunnel, handledEventsToo: true);
        Activated += OnWindowActivated;

        Title = AppInfo.AppName;
        HeaderTitle.Text = AppInfo.AppName;
        if (AppInfo.AppIcon != null)
        {
            Icon = new WindowIcon(AppInfo.AppIcon);
            HeaderIcon.Source = AppInfo.AppIcon;
        }

        // Initialize localization (auto-creates guide file in Settings/Localization/)
        var localization = new Localization(Setting.LocalizationDir);

        // Hook up global ErrorHandler
        ErrorHandler.Localization = localization;
        ErrorHandler.ShowAlertCallback = ShowAlert;

        // Load settings & ensure directories (<Documents>/SilverDashboard/...)
        var hasConfig = Setting.TryLoadSetting();
        localization.SetLanguage(Setting.Language);
        Setting.ApplyTheme();
        Setting.ApplyAccentColor();
        CloseSymbol.Source = AppIconService.CreateImage("close", 9).Source;

        // Initialize custom window decoration (CSD) behavior & resize handles
        SetupCustomWindowDecoration();

        _state = new AppState(localization);

        var launchDash = new LaunchDash(_state, ShowSmallModal);
        var quickRunner = new QuickRunner(_state, ShowSmallModal);
        var todoDash = new TodoDash(_state, _dragDropPreview, ShowSmallModal);

        _workspace = new WorkspaceModel();
        _sidebar = new SidebarModel(
            _state,
            launchDash,
            quickRunner,
            todoDash,
            content => _workspace.SetContent(content),
            OpenSettingsModal,
            ShowSmallModal,
            _dragDropPreview);

        SidebarHost.Content = _sidebar.View;
        WorkspaceHost.Content = _workspace.View;

        _workspace.Initialize();
        _sidebar.Initialize();
        Opened += OnWindowOpened;
        Closed += OnWindowClosed;

        SmallModalBackdrop.PointerPressed += (_, _) =>
        {
            if (_activeSmallModal?.CanCloseOnBackdrop == true)
                _activeSmallModal.Close();
        };

        // First launch onboarding wizard if confg.conf does not exist
        if (!hasConfig)
            OpenOnboardingWizard();
    }

    /// @brief Wires custom window movement, resize, and title-bar controls.
    private void SetupCustomWindowDecoration()
    {
        // Drag window by header, double-click to maximize/restore
        WindowHeaderGrid.PointerPressed += (_, e) =>
        {
            if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
                return;

            if (e.ClickCount == 2)
            {
                ToggleMaximize();
                return;
            }

            BeginMoveDrag(e);
        };

        // Window control circles: Minimize (green), Maximize (lightOrange), Close (red)
        MinBtn.PointerEntered += (_, _) => { _minHovered = true; UpdateWindowControlVisuals(); };
        MinBtn.PointerExited += (_, _) => { _minHovered = false; UpdateWindowControlVisuals(); };
        MinBtn.PointerPressed += (_, e) =>
        {
            if (e.GetCurrentPoint(MinBtn).Properties.IsLeftButtonPressed)
            {
                e.Handled = true;
                WindowState = WindowState.Minimized;
            }
        };

        MaxBtn.PointerEntered += (_, _) => { _maxHovered = true; UpdateWindowControlVisuals(); };
        MaxBtn.PointerExited += (_, _) => { _maxHovered = false; UpdateWindowControlVisuals(); };
        MaxBtn.PointerPressed += (_, e) =>
        {
            if (e.GetCurrentPoint(MaxBtn).Properties.IsLeftButtonPressed)
            {
                e.Handled = true;
                ToggleMaximize();
            }
        };

        CloseBtn.PointerEntered += (_, _) => { _closeHovered = true; UpdateWindowControlVisuals(); };
        CloseBtn.PointerExited += (_, _) => { _closeHovered = false; UpdateWindowControlVisuals(); };
        CloseBtn.PointerPressed += (_, e) =>
        {
            if (e.GetCurrentPoint(CloseBtn).Properties.IsLeftButtonPressed)
            {
                e.Handled = true;
                Close();
            }
        };

        // Inactive window state turns circles neutral until hovered
        Activated += (_, _) => UpdateWindowControlVisuals();
        Deactivated += (_, _) => UpdateWindowControlVisuals();
        ActualThemeVariantChanged += (_, _) =>
        {
            UpdateWindowControlVisuals();
            if (string.Equals(Setting.AccentColor, Setting.ThemeAccentOption, StringComparison.OrdinalIgnoreCase))
                Setting.ApplyAccentColor();
        };
        PropertyChanged += (_, e) =>
        {
            if (e.Property == WindowStateProperty)
            {
                UpdateResizeHandlesVisibility();
                UpdateWindowControlVisuals();
            }
        };

        // 8-direction resize handles
        WireResizeHandle(ResizeTop, WindowEdge.North);
        WireResizeHandle(ResizeBottom, WindowEdge.South);
        WireResizeHandle(ResizeLeft, WindowEdge.West);
        WireResizeHandle(ResizeRight, WindowEdge.East);
        WireResizeHandle(ResizeTopLeft, WindowEdge.NorthWest);
        WireResizeHandle(ResizeTopRight, WindowEdge.NorthEast);
        WireResizeHandle(ResizeBottomLeft, WindowEdge.SouthWest);
        WireResizeHandle(ResizeBottomRight, WindowEdge.SouthEast);

        UpdateWindowControlVisuals();
        UpdateResizeHandlesVisibility();
    }

    /// @brief Releases event handlers, timers, views, modals, and application callbacks on close.
    private void OnWindowClosed(object? sender, EventArgs e)
    {
        Closed -= OnWindowClosed;
        Activated -= OnWindowActivated;
        _idleCleanupTimer.Stop();
        _idleCleanupTimer.Tick -= OnIdleCleanupTimerTick;
        RootOverlayGrid.RemoveHandler(DragDrop.DragOverEvent, OnDragOver);
        _dragDropPreview.Dispose();
        RemoveHandler(InputElement.PointerPressedEvent, OnPointerActivity);
        RemoveHandler(InputElement.PointerMovedEvent, OnPointerActivity);
        RemoveHandler(InputElement.PointerWheelChangedEvent, OnPointerActivity);
        RemoveHandler(InputElement.KeyDownEvent, OnKeyActivity);
        _activeSmallModal?.Close();
        _activeFullScreenModal?.Close();
        _activeAlert?.Close();
        _sidebar.Dispose();
        _workspace.Dispose();
        _state.Dispose();
        SidebarHost.Content = null;
        WorkspaceHost.Content = null;
        ErrorHandler.ShowAlertCallback = null;
        ErrorHandler.Localization = null;
    }

    /// @brief Starts idle cleanup and asynchronously initializes the notebook catalog after opening.
    private async void OnWindowOpened(object? sender, EventArgs e)
    {
        Opened -= OnWindowOpened;
        _idleCleanupTimer.Start();
        await Task.WhenAll(
            _state.InitializeNotebookCatalogAsync(),
            _state.InitializeDashboardDataAsync());
    }

    /// @brief Restarts the idle cleanup timer when the window activates.
    private void OnWindowActivated(object? sender, EventArgs e)
    {
        ResetIdleCleanupTimer();
    }

    /// @brief Restarts the timer that schedules background memory cleanup.
    private void ResetIdleCleanupTimer()
    {
        _idleCleanupTimer.Stop();
        _idleCleanupTimer.Start();
    }

    /// @brief Resets idle cleanup after pointer activity.
    private void OnPointerActivity(object? sender, PointerEventArgs e)
    {
        ResetIdleCleanupTimer();
    }

    /// @brief Resets idle cleanup after keyboard activity.
    private void OnKeyActivity(object? sender, KeyEventArgs e)
    {
        ResetIdleCleanupTimer();
    }

    /// @brief Updates the drag preview from the current drag event.
    private void OnDragOver(object? sender, DragEventArgs e)
    {
        _dragDropPreview.Update(e);
    }

    /// @brief Schedules a non-blocking, serialized garbage-collection cycle after inactivity.
    private void OnIdleCleanupTimerTick(object? sender, EventArgs e)
    {
        if (Interlocked.CompareExchange(ref _memoryCleanupRunning, 1, 0) != 0)
            return;

        _ = Task.Run(static () =>
        {
            try
            {
                GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: false);
                GC.WaitForPendingFinalizers();
                GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: false);
            }
            finally
            {
                Volatile.Write(ref _memoryCleanupRunning, 0);
            }
        });
    }

    /// @brief Connects a resize handle to the corresponding native window resize operation.
    /// @param handle Control receiving pointer presses.
    /// @param edge Window edge or corner represented by the handle.
    private void WireResizeHandle(Control handle, WindowEdge edge)
    {
        handle.PointerPressed += (_, e) =>
        {
            if (WindowState == WindowState.Maximized || WindowState == WindowState.FullScreen)
                return;

            if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            {
                e.Handled = true;
                BeginResizeDrag(edge, e);
            }
        };
    }

    /// @brief Shows resize handles and rounded borders only when the window is resizable.
    private void UpdateResizeHandlesVisibility()
    {
        var canResize = WindowState == WindowState.Normal;
        ResizeTop.IsVisible = canResize;
        ResizeBottom.IsVisible = canResize;
        ResizeLeft.IsVisible = canResize;
        ResizeRight.IsVisible = canResize;
        ResizeTopLeft.IsVisible = canResize;
        ResizeTopRight.IsVisible = canResize;
        ResizeBottomLeft.IsVisible = canResize;
        ResizeBottomRight.IsVisible = canResize;

        // Remove 1px outer border and rounded corners when maximized so edges sit flush
        OuterFrameBorder.BorderThickness = canResize ? new Thickness(1) : new Thickness(0);
        OuterFrameBorder.CornerRadius = canResize ? new CornerRadius(14) : new CornerRadius(0);
    }

    /// @brief Switches the window between maximized and normal states.
    private void ToggleMaximize()
    {
        WindowState = WindowState == WindowState.Maximized
            ? WindowState.Normal
            : WindowState.Maximized;
    }

    /// @brief Resolves a theme brush or color resource with a hexadecimal fallback.
    /// @param key Resource key.
    /// @param fallbackHex Fallback color in hexadecimal form.
    /// @return Brush resolved from the current theme or created from the fallback.
    private IBrush GetBrushResource(string key, string fallbackHex)
    {
        if (Application.Current != null &&
            Application.Current.TryGetResource(key, ActualThemeVariant, out var res))
        {
            if (res is IBrush b)
                return b;
            if (res is Color c)
                return new SolidColorBrush(c);
        }
        return new SolidColorBrush(Color.Parse(fallbackHex));
    }

    /// @brief Updates title-bar control colors and hover symbols for the current window state.
    private void UpdateWindowControlVisuals()
    {
        var active = IsActive;
        var neutralBrush = GetBrushResource("BorderDividerBrush", "#282828");

        MinBtn.Background = (active || _minHovered) ? GetBrushResource("StatusGreenBrush", "#008744") : neutralBrush;
        MaxBtn.Background = (active || _maxHovered) ? GetBrushResource("StatusOrangeBrush", "#FFB060") : neutralBrush;
        CloseBtn.Background = (active || _closeHovered) ? GetBrushResource("StatusRedBrush", "#FF6060") : neutralBrush;

        MinSymbol.IsVisible = _minHovered;
        MaxSymbol.IsVisible = _maxHovered;
        CloseSymbol.IsVisible = _closeHovered;
    }

    /// @brief Creates and displays the settings workflow.
    private void OpenSettingsModal()
    {
        var modal = SettingsModalContent.Create(
            _state,
            ShowSmallModal,
            notice =>
            {
                ShowSmallModal(SmallModal.CreateInfo(
                    _state.T("settings_title"),
                    notice,
                    _state.T("btn_ok")));
            },
            OpenOnboardingWizard);
        ShowFullScreenModal(modal);
    }

    /// @brief Creates and displays the first-run onboarding workflow.
    private void OpenOnboardingWizard()
    {
        ShowSmallModal(OnboardingModalContent.Create(
            _state,
            () => _workspace.CurrentContent?.OnActivated(),
            message => ShowSmallModal(SmallModal.CreateInfo(
                _state.T("settings_restart_title"),
                message,
                _state.T("btn_ok")))));
    }

    /// @brief Replaces the current full-screen modal and displays the supplied modal.
    /// @param modal Modal to display.
    public void ShowFullScreenModal(FullScreenModal modal)
    {
        _activeFullScreenModal?.Close();
        _activeFullScreenModal = modal;
        FullScreenModalLayer.Children.Clear();
        FullScreenModalLayer.Children.Add(modal);
        FullScreenModalLayer.IsVisible = true;

        modal.Closed += (_, _) =>
        {
            FullScreenModalLayer.Children.Remove(modal);
            if (ReferenceEquals(_activeFullScreenModal, modal))
            {
                FullScreenModalLayer.IsVisible = false;
                _activeFullScreenModal = null;
            }
        };
    }

    /// @brief Replaces the current small modal, blurs the underlying content, and displays it.
    /// @param modal Modal to display.
    public void ShowSmallModal(SmallModal modal)
    {
        _activeSmallModal?.Close();
        _activeSmallModal = modal;

        SmallModalLayer.Children.Clear();
        SmallModalLayer.Children.Add(modal);
        SmallModalBackdrop.IsVisible = true;
        SmallModalLayer.IsVisible = true;

        // Blur application underneath per Design/src/elements.md #09
        ShellGrid.Effect = new BlurEffect { Radius = 8 };
        FullScreenModalLayer.Effect = new BlurEffect { Radius = 8 };

        modal.Closed += (_, _) =>
        {
            SmallModalLayer.Children.Remove(modal);
            if (!ReferenceEquals(_activeSmallModal, modal))
                return;

            SmallModalLayer.IsVisible = false;
            SmallModalBackdrop.IsVisible = false;
            ShellGrid.Effect = null;
            FullScreenModalLayer.Effect = null;
            _activeSmallModal = null;
        };
    }

    /// @brief Replaces the current alert and displays one alert at a time.
    /// @param title Alert heading.
    /// @param message Alert details.
    public void ShowAlert(string title, string message)
    {
        // Only ONE error alert allowed at a time per Design/src/elements.md #08
        _activeAlert?.Close();
        AlertLayer.Children.Clear();

        var alert = new Alerts(title, message);
        alert.SetCloseIconControl(AppIconService.CreateImage("close", 12));
        _activeAlert = alert;
        AlertLayer.Children.Add(alert);
        AlertLayer.IsVisible = true;

        alert.Closed += (_, _) =>
        {
            AlertLayer.Children.Remove(alert);
            if (AlertLayer.Children.Count == 0)
                AlertLayer.IsVisible = false;
            if (_activeAlert == alert)
                _activeAlert = null;
        };
    }
}
