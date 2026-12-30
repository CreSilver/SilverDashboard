using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using AppLib.Buttons;
using AppLib.Modals;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using SilverDashboard.Core;
using SilverDashboard.Models;
using SilverDashboard.Services;
using SilverDashboard.Views;

namespace SilverDashboard.ViewModels;

/// @brief Provides the dashboard overview, pinned applications, clock, stopwatch, and countdown timer.
public class LaunchDash : IWorkspaceContent, IDisposable
{
    /// @brief Adjusts a timer value while retaining the icon-button visual behavior.
    private sealed class TimerAdjustButton : OnlyIconButton
    {
        /// @brief Creates a timer adjustment button.
        /// @param text Button glyph.
        /// @param tooltip Button tooltip.
        public TimerAdjustButton(string text, string tooltip) : base(text, tooltip)
        {
        }

        /// @brief Preserves an elevated background when the adjustment button is disabled.
        protected override void ApplyVisualState()
        {
            base.ApplyVisualState();
            if (IsEnabled)
                return;

            var background = Application.Current?.TryGetResource(
                    "BgElevatedBrush",
                    ActualThemeVariant,
                    out var resource) == true &&
                resource is IBrush brush
                    ? brush
                    : new SolidColorBrush(GetThemeColor(
                        "BgElevatedBrush",
                        Color.Parse("#282828")));
            Background = background;
            BorderBrush = background;
            Foreground = background;
            ApplyForeground(background);
        }
    }

    private readonly AppState _state;
    private readonly Action<SmallModal> _showModal;
    private readonly ScrollViewer _scrollView;
    private readonly StackPanel _root;
    private readonly List<IDisposable> _renderedIconBitmaps = new();
    private readonly List<MusicPlayer> _musicWidgets = new();

    // Clock display
    private readonly DispatcherTimer _clockTimer;
    private TextBlock? _clockText;
    private TextBlock? _dateText;

    // Stopwatch state
    private readonly Stopwatch _stopwatch = new();
    private readonly DispatcherTimer _stopwatchTimer;
    private TextBlock? _stopwatchDisplay;

    // Timer state
    private readonly DispatcherTimer _countdownTimer;
    private TimeSpan _remaining = TimeSpan.FromMinutes(5);
    private TimeSpan _configuredDuration = TimeSpan.FromMinutes(5);
    private bool _timerRunning;
    private NumericUpDown? _hourInput;
    private NumericUpDown? _minInput;
    private NumericUpDown? _secInput;
    private readonly List<Button> _timerAdjustButtons = new();
    private bool _isActive;
    private bool _disposed;

    public string Id => "launch_dash";
    public string Title => _state.T("sidebar_launch_dash");
    public string Icon => "🏠";
    public IBrush AccentBorderBrush => Setting.GetAccentBrush();

    /// @brief Creates the dashboard and subscribes to application and settings changes.
    /// @param state Shared application state.
    /// @param showModal Callback used to display timer completion information.
    public LaunchDash(AppState state, Action<SmallModal> showModal)
    {
        _state = state;
        _showModal = showModal;

        _root = new StackPanel
        {
            Spacing = 14,
            Margin = new Thickness(20)
        };

        _scrollView = new ScrollViewer
        {
            Content = _root,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            AllowAutoHide = false
        };

        _clockTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _clockTimer.Tick += OnClockTick;
        _clockTimer.Start();

        _stopwatchTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
        _stopwatchTimer.Tick += OnStopwatchTick;

        _countdownTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _countdownTimer.Tick += OnCountdownTimerTick;

        _state.TodosChanged += OnDashboardDataChanged;
        _state.QuickAppsChanged += OnDashboardDataChanged;
        _state.MusicPinsChanged += OnDashboardDataChanged;
        Setting.SettingsSaved += OnDashboardDataChanged;
        Setting.AccentColorChanged += OnDashboardDataChanged;
    }

    /// @brief Gets the scrollable dashboard view.
    /// @return Dashboard control.
    public Control GetView() => _scrollView;

    /// @brief Rebuilds dashboard content when the workspace activates this view.
    public void OnActivated()
    {
        if (_disposed)
            return;

        _isActive = true;
        if (!_clockTimer.IsEnabled)
            _clockTimer.Start();
        _ = _state.InitializeDashboardDataAsync();
        Rebuild();
    }

    /// @brief Releases visual trees, bitmaps, and music widgets while keeping active timers running.
    public bool OnDeactivated()
    {
        if (_disposed || !_isActive)
            return true;

        _isActive = false;
        _clockTimer.Stop();
        foreach (var widget in _musicWidgets) widget.Dispose();
        _musicWidgets.Clear();
        _root.Children.Clear();
        DisposeRenderedIconBitmaps();
        _clockText = null;
        _dateText = null;
        _stopwatchDisplay = null;
        _hourInput = null;
        _minInput = null;
        _secInput = null;
        _timerAdjustButtons.Clear();
        return true;
    }

    /// @brief Stops timers, unsubscribes events, and releases generated visual resources.
    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        _clockTimer.Stop();
        _stopwatchTimer.Stop();
        _countdownTimer.Stop();
        _stopwatch.Stop();
        _clockTimer.Tick -= OnClockTick;
        _stopwatchTimer.Tick -= OnStopwatchTick;
        _countdownTimer.Tick -= OnCountdownTimerTick;
        _state.TodosChanged -= OnDashboardDataChanged;
        _state.QuickAppsChanged -= OnDashboardDataChanged;
        _state.MusicPinsChanged -= OnDashboardDataChanged;
        foreach (var widget in _musicWidgets) widget.Dispose();
        _musicWidgets.Clear();
        Setting.SettingsSaved -= OnDashboardDataChanged;
        Setting.AccentColorChanged -= OnDashboardDataChanged;
        _root.Children.Clear();
        DisposeRenderedIconBitmaps();
        _scrollView.Content = null;
        _clockText = null;
        _dateText = null;
        _stopwatchDisplay = null;
        _hourInput = null;
        _minInput = null;
        _secInput = null;
        _timerAdjustButtons.Clear();
    }

    /// @brief Reconstructs the dashboard from current application data.
    private void Rebuild()
    {
        if (_disposed)
            return;

        foreach (var widget in _musicWidgets) widget.Dispose();
        _musicWidgets.Clear();
        _root.Children.Clear();
        DisposeRenderedIconBitmaps();

        // 1. Hero Header: Greeting left, live clock & date right
        var greetingText = string.IsNullOrWhiteSpace(Setting.UserName)
            ? _state.T("welcome_title_anonymous")
            : string.Format(_state.T("welcome_title"), Setting.UserName);

        var greeting = UiHelpers.CreateText(greetingText, 24, FontWeight.Bold);
        greeting.VerticalAlignment = VerticalAlignment.Center;

        _clockText = new TextBlock
        {
            Text = DateTime.Now.ToString("HH:mm"),
            FontSize = 22,
            FontWeight = FontWeight.SemiBold,
            FontFamily = new FontFamily("Consolas, JetBrains Mono, Liberation Mono, Monospace"),
            HorizontalAlignment = HorizontalAlignment.Right
        };
        _clockText.Bind(TextBlock.ForegroundProperty, _clockText.GetResourceObservable("TextPrimaryBrush"));

        _dateText = new TextBlock
        {
            Text = DateTime.Now.ToString("dddd, dd. MM. yyyy"),
            FontSize = 12,
            HorizontalAlignment = HorizontalAlignment.Right
        };
        _dateText.Bind(TextBlock.ForegroundProperty, _dateText.GetResourceObservable("TextSecondaryBrush"));

        var clockStack = new StackPanel
        {
            Spacing = 2,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { _clockText, _dateText }
        };

        var heroGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 16 };
        Grid.SetColumn(greeting, 0);
        Grid.SetColumn(clockStack, 1);
        heroGrid.Children.Add(greeting);
        heroGrid.Children.Add(clockStack);

        _root.Children.Add(heroGrid);

        var headerDivider = new Border { Height = 1 };
        headerDivider.Bind(Border.BackgroundProperty, headerDivider.GetResourceObservable("BorderSubtleBrush"));
        _root.Children.Add(headerDivider);

        // 2. To-Do on the left; Quick Access and tools on the right
        var todoBox = BuildTodoOverviewBox();
        var rightColumn = new StackPanel { Spacing = 14 };
        if (_state.MusicPins.Any(item => item.IsPinned))
        {
            var musicWidget = new MusicPlayer(
                _state,
                framed: true,
                showTitle: true,
                manageButtonText: _state.T("quickrunner_open_full"),
                onManage: () => _state.NavigateTo("quick_runner"));
            _musicWidgets.Add(musicWidget);
            rightColumn.Children.Add(musicWidget);
        }
        if (_state.QuickApps.Any(app => app.PinnedSlot is >= 0 and < QuickAppItem.MaxPinnedApps))
            rightColumn.Children.Add(BuildQuickAppsBox());
        rightColumn.Children.Add(BuildStopwatchBox());
        rightColumn.Children.Add(BuildTimerBox());

        var dashboardGrid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("0.8*,1.2*"),
            ColumnSpacing = 14
        };
        Grid.SetColumn(todoBox, 0);
        Grid.SetColumn(rightColumn, 1);
        dashboardGrid.Children.Add(todoBox);
        dashboardGrid.Children.Add(rightColumn);
        _root.Children.Add(dashboardGrid);
    }

    /// @brief Builds the summary of pinned tasks and their completion state.
    /// @return Box containing the task overview.
    private Border BuildTodoOverviewBox()
    {
        var mainTodos = _state.Todos.Where(t => t.IsMain).OrderBy(t => t.IsCompleted).ToList();
        var doneCount = mainTodos.Count(t => t.IsCompleted);

        var headerDock = new DockPanel { LastChildFill = false };
        var title = UiHelpers.CreateText(_state.T("todo_overview_title"), 15, FontWeight.SemiBold);
        title.VerticalAlignment = VerticalAlignment.Center;
        DockPanel.SetDock(title, Dock.Left);

        var rightHeader = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            VerticalAlignment = VerticalAlignment.Center
        };

        if (mainTodos.Count > 0)
        {
            var countText = UiHelpers.CreateText(
                $"{doneCount}/{mainTodos.Count}",
                15,
                FontWeight.SemiBold);
            countText.VerticalAlignment = VerticalAlignment.Center;
            rightHeader.Children.Add(countText);
        }

        var openTodoBtn = new StandardButton(_state.T("todo_open_full"));
        openTodoBtn.Padding = new Thickness(8, 4);
        openTodoBtn.Click += (_, _) => _state.NavigateTo("todo_dash");
        rightHeader.Children.Add(openTodoBtn);
        DockPanel.SetDock(rightHeader, Dock.Right);

        headerDock.Children.Add(title);
        headerDock.Children.Add(rightHeader);

        var divider = new Border { Height = 2, Margin = new Thickness(0, 2) };
        divider.Bind(Border.BackgroundProperty, divider.GetResourceObservable("BorderSubtleBrush"));

        var todoContent = new StackPanel { Spacing = 8 };
        todoContent.Children.Add(headerDock);
        todoContent.Children.Add(divider);

        if (mainTodos.Count == 0)
        {
            var emptyText = UiHelpers.CreateText(_state.T("todo_empty"), 13, secondary: true);
            emptyText.Margin = new Thickness(0, 10, 0, 10);
            todoContent.Children.Add(emptyText);
        }
        else
        {
            foreach (var todo in mainTodos.Take(8))
            {
                var cb = new CheckBox
                {
                    IsChecked = todo.IsCompleted,
                    Content = new TextBlock
                    {
                        Text = todo.Title,
                        TextDecorations = todo.IsCompleted ? TextDecorations.Strikethrough : null,
                        FontSize = 13,
                        TextTrimming = TextTrimming.CharacterEllipsis
                    }
                };
                cb.IsCheckedChanged += (_, _) =>
                {
                    todo.IsCompleted = cb.IsChecked ?? false;
                    _state.SaveAndNotifyTodos();
                };
                todoContent.Children.Add(cb);
            }
        }

        return UiHelpers.CreateBox(todoContent, 16);
    }

    /// @brief Builds the grid of pinned quick-launch applications.
    /// @return Box containing quick-access controls.
    private Border BuildQuickAppsBox()
    {
        var pinned = _state.QuickApps
            .Where(a => a.PinnedSlot is >= 0 and < QuickAppItem.MaxPinnedApps)
            .OrderBy(a => a.PinnedSlot)
            .ToList();

        var headerDock = new DockPanel { LastChildFill = false };
        var title = UiHelpers.CreateText(_state.T("quick_apps_title"), 15, FontWeight.SemiBold);
        title.VerticalAlignment = VerticalAlignment.Center;
        DockPanel.SetDock(title, Dock.Left);

        var manageBtn = new StandardButton(_state.T("quickrunner_open_full"));
        manageBtn.Padding = new Thickness(8, 4);
        manageBtn.Click += (_, _) => _state.NavigateTo("quick_runner");
        DockPanel.SetDock(manageBtn, Dock.Right);

        headerDock.Children.Add(title);
        headerDock.Children.Add(manageBtn);

        var divider = new Border { Height = 2, Margin = new Thickness(0, 2) };
        divider.Bind(Border.BackgroundProperty, divider.GetResourceObservable("BorderSubtleBrush"));

        var stack = new StackPanel { Spacing = 8 };
        stack.Children.Add(headerDock);
        stack.Children.Add(divider);

        if (pinned.Count > 0)
        {
            var grid = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,*"),
                RowDefinitions = new RowDefinitions("Auto,Auto,Auto,Auto"),
                ColumnSpacing = 8,
                RowSpacing = 8
            };

            for (var i = 0; i < pinned.Count && i < QuickAppItem.MaxPinnedApps; i++)
            {
                var app = pinned[i];
                var name = UiHelpers.CreateText(app.Name, 13, FontWeight.Medium);
                name.TextTrimming = TextTrimming.CharacterEllipsis;
                var btn = new StandardButton
                {
                    Content = new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        Spacing = 8,
                        Children = { UiHelpers.CreateAppIcon(app.IconData, 24, _renderedIconBitmaps, useGenericSvgFallback: true), name }
                    },
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    HorizontalContentAlignment = HorizontalAlignment.Left,
                    Height = 46,
                    Padding = new Thickness(8, 6)
                };
                btn.Click += (_, _) => _state.LaunchApp(app);
                Grid.SetRow(btn, i / 2);
                Grid.SetColumn(btn, i % 2);
                grid.Children.Add(btn);
            }

            stack.Children.Add(grid);
        }

        return UiHelpers.CreateBox(stack, 16);
    }

    /// @brief Builds the stopwatch display and its start, pause, and reset controls.
    /// @return Box containing the stopwatch.
    private Border BuildStopwatchBox()
    {
        _stopwatchDisplay = new TextBlock
        {
            Text = FormatStopwatch(_stopwatch.Elapsed),
            FontSize = 32,
            FontWeight = FontWeight.Bold,
            HorizontalAlignment = HorizontalAlignment.Center,
            FontFamily = new FontFamily("Consolas, JetBrains Mono, Liberation Mono, Monospace"),
            Margin = new Thickness(0, 10, 0, 10)
        };
        _stopwatchDisplay.Bind(TextBlock.ForegroundProperty, _stopwatchDisplay.GetResourceObservable("TextPrimaryBrush"));

        var startPause = new AllowButton(_stopwatch.IsRunning ? _state.T("btn_pause") : _state.T("btn_start"))
        {
            MinWidth = 96
        };
        startPause.SetIconControl(AppIconService.CreateImage(_stopwatch.IsRunning ? "pause" : "play", 16));
        startPause.Click += (_, _) =>
        {
            if (_stopwatch.IsRunning)
            {
                _stopwatch.Stop();
                _stopwatchTimer.Stop();
                startPause.Text = _state.T("btn_start");
                startPause.SetIconControl(AppIconService.CreateImage("play", 16));
            }
            else
            {
                _stopwatch.Start();
                _stopwatchTimer.Start();
                startPause.Text = _state.T("btn_pause");
                startPause.SetIconControl(AppIconService.CreateImage("pause", 16));
            }
        };

        var reset = new StandardButton(_state.T("btn_reset"))
        {
            MinWidth = 84
        };
        reset.SetIconControl(AppIconService.CreateImage("refresh-restart", 16));
        reset.Click += (_, _) =>
        {
            _stopwatch.Reset();
            _stopwatchTimer.Stop();
            startPause.Text = _state.T("btn_start");
            startPause.SetIconControl(AppIconService.CreateImage("play", 16));
            UpdateStopwatchText();
        };

        var title = UiHelpers.CreateText(_state.T("stopwatch_title"), 15, FontWeight.SemiBold);
        title.HorizontalAlignment = HorizontalAlignment.Center;

        var stack = new StackPanel
        {
            Spacing = 6,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                title,
                _stopwatchDisplay,
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Spacing = 8,
                    Children = { startPause, reset }
                }
            }
        };

        return UiHelpers.CreateBox(stack, 16);
    }

    /// @brief Builds the countdown inputs and timer controls.
    /// @return Box containing the countdown timer.
    private Border BuildTimerBox()
    {
        _timerAdjustButtons.Clear();
        _hourInput = CreateTimerValueInput(0, 999, (int)_remaining.TotalHours, 60);
        _minInput = CreateTimerValueInput(0, 59, _remaining.Minutes, 44);
        _secInput = CreateTimerValueInput(0, 59, _remaining.Seconds, 44);
        SetTimerInputsEnabled(!_timerRunning);
        _hourInput.ValueChanged += (_, _) => UpdateTimerFromInputs();
        _minInput.ValueChanged += (_, _) => UpdateTimerFromInputs();
        _secInput.ValueChanged += (_, _) => UpdateTimerFromInputs();

        var inputsRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Center,
            Spacing = 2,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 0, 4),
            Children =
            {
                CreateTimerUnitEditor(
                    "timer_increase_hours",
                    "timer_decrease_hours",
                    _hourInput,
                    1),
                CreateTimerSeparator(),
                CreateTimerUnitEditor(
                    "timer_increase_minutes",
                    "timer_decrease_minutes",
                    _minInput,
                    1),
                CreateTimerSeparator(),
                CreateTimerUnitEditor(
                    "timer_increase_seconds",
                    "timer_decrease_seconds",
                    _secInput,
                    1)
            }
        };

        var startPause = new AllowButton(_timerRunning ? _state.T("btn_pause") : _state.T("btn_start"))
        {
            MinWidth = 96
        };
        startPause.SetIconControl(AppIconService.CreateImage(_timerRunning ? "pause" : "play", 16));
        startPause.Click += (_, _) =>
        {
            if (_timerRunning)
            {
                _countdownTimer.Stop();
                _timerRunning = false;
                SetTimerInputsEnabled(true);
                startPause.Text = _state.T("btn_start");
                startPause.SetIconControl(AppIconService.CreateImage("play", 16));
            }
            else
            {
                if (_remaining <= TimeSpan.Zero)
                {
                    _remaining = GetTimerInputDuration();
                }
                if (_remaining > TimeSpan.Zero)
                {
                    _timerRunning = true;
                    _countdownTimer.Start();
                    SetTimerInputsEnabled(false);
                    startPause.Text = _state.T("btn_pause");
                    startPause.SetIconControl(AppIconService.CreateImage("pause", 16));
                }
            }
        };

        var reset = new StandardButton(_state.T("btn_reset"))
        {
            MinWidth = 84
        };
        reset.SetIconControl(AppIconService.CreateImage("refresh-restart", 16));
        reset.Click += (_, _) =>
        {
            _countdownTimer.Stop();
            _timerRunning = false;
            _remaining = _configuredDuration;
            SyncTimerInputs();
            SetTimerInputsEnabled(true);
            startPause.Text = _state.T("btn_start");
            startPause.SetIconControl(AppIconService.CreateImage("play", 16));
        };

        var title = UiHelpers.CreateText(_state.T("timer_title"), 15, FontWeight.SemiBold);
        title.HorizontalAlignment = HorizontalAlignment.Center;

        var stack = new StackPanel
        {
            Spacing = 6,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                title,
                inputsRow,
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Spacing = 8,
                    Children = { startPause, reset }
                }
            }
        };

        return UiHelpers.CreateBox(stack, 16);
    }

    /// @brief Refreshes the displayed local time and date.
    private void UpdateClock()
    {
        if (_clockText != null)
            _clockText.Text = DateTime.Now.ToString("HH:mm");
        if (_dateText != null)
            _dateText.Text = DateTime.Now.ToString("dddd, dd. MM. yyyy");
    }

    /// @brief Refreshes the clock after a clock timer tick.
    private void OnClockTick(object? sender, EventArgs e) => UpdateClock();

    /// @brief Refreshes stopwatch text after a stopwatch timer tick.
    private void OnStopwatchTick(object? sender, EventArgs e) => UpdateStopwatchText();

    /// @brief Advances the countdown after a timer tick.
    private void OnCountdownTimerTick(object? sender, EventArgs e) => OnCountdownTick();

    /// @brief Rebuilds the dashboard after task, application, or settings data changes.
    private void OnDashboardDataChanged(object? sender, EventArgs e)
    {
        if (_isActive)
            Rebuild();
    }

    /// @brief Disposes and removes all cached icon bitmaps owned by this view.
    private void DisposeRenderedIconBitmaps()
    {
        foreach (var bitmap in _renderedIconBitmaps)
            bitmap.Dispose();
        _renderedIconBitmaps.Clear();
    }

    /// @brief Writes the current elapsed stopwatch value to its display.
    private void UpdateStopwatchText()
    {
        if (_stopwatchDisplay != null)
            _stopwatchDisplay.Text = FormatStopwatch(_stopwatch.Elapsed);
    }

    /// @brief Recalculates the configured countdown from editable hour, minute, and second values.
    private void UpdateTimerFromInputs()
    {
        if (_timerRunning || _hourInput == null || _minInput == null || _secInput == null)
            return;

        _remaining = GetTimerInputDuration();
        _configuredDuration = _remaining;
    }

    /// @brief Enables or disables all timer inputs and adjustment buttons.
    /// @param enabled Whether timer values can be edited.
    private void SetTimerInputsEnabled(bool enabled)
    {
        if (_hourInput != null)
        {
            _hourInput.IsReadOnly = !enabled;
            _hourInput.AllowSpin = enabled;
            _hourInput.Focusable = enabled;
            _hourInput.IsHitTestVisible = enabled;
        }
        if (_minInput != null)
        {
            _minInput.IsReadOnly = !enabled;
            _minInput.AllowSpin = enabled;
            _minInput.Focusable = enabled;
            _minInput.IsHitTestVisible = enabled;
        }
        if (_secInput != null)
        {
            _secInput.IsReadOnly = !enabled;
            _secInput.AllowSpin = enabled;
            _secInput.Focusable = enabled;
            _secInput.IsHitTestVisible = enabled;
        }
        foreach (var button in _timerAdjustButtons)
            button.IsEnabled = enabled;
    }

    /// @brief Combines an input with increase and decrease controls for one time unit.
    /// @param increaseTooltipKey Localization key for the increase tooltip.
    /// @param decreaseTooltipKey Localization key for the decrease tooltip.
    /// @param input Numeric input for the time unit.
    /// @param step Amount applied by each adjustment control.
    /// @return Editor control for the selected time unit.
    private Control CreateTimerUnitEditor(
        string increaseTooltipKey,
        string decreaseTooltipKey,
        NumericUpDown input,
        int step)
    {
        var increase = CreateTimerAdjustButton(
            "+",
            increaseTooltipKey,
            input,
            step);
        var decrease = CreateTimerAdjustButton(
            "-",
            decreaseTooltipKey,
            input,
            -step);
        return new StackPanel
        {
            Spacing = 4,
            HorizontalAlignment = HorizontalAlignment.Center,
            Children =
            {
                increase,
                input,
                decrease
            }
        };
    }

    /// @brief Creates a bounded numeric input for one countdown time unit.
    /// @param minimum Minimum permitted value.
    /// @param maximum Maximum permitted value.
    /// @param value Initial value.
    /// @param width Input width.
    /// @return Configured numeric input control.
    private NumericUpDown CreateTimerValueInput(
        int minimum,
        int maximum,
        int value,
        double width)
    {
        var input = new NumericUpDown
        {
            Minimum = minimum,
            Maximum = maximum,
            Value = value,
            Width = width,
            Height = 46,
            Increment = 1,
            FormatString = "00",
            ShowButtonSpinner = false,
            Padding = new Thickness(0),
            BorderThickness = new Thickness(0),
            BorderBrush = Brushes.Transparent,
            Background = Brushes.Transparent,
            FontSize = 32,
            FontWeight = FontWeight.Bold,
            FontFamily = new FontFamily("Consolas, JetBrains Mono, Liberation Mono, Monospace"),
            TextAlignment = TextAlignment.Center,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center
        };
        input.Bind(
            NumericUpDown.ForegroundProperty,
            input.GetResourceObservable("TextPrimaryBrush"));
        return input;
    }

    /// @brief Creates the colon separator between countdown input fields.
    /// @return Theme-aware separator text block.
    private TextBlock CreateTimerSeparator()
    {
        var separator = new TextBlock
        {
            Text = ":",
            FontSize = 32,
            FontWeight = FontWeight.Bold,
            FontFamily = new FontFamily("Consolas, JetBrains Mono, Liberation Mono, Monospace"),
            VerticalAlignment = VerticalAlignment.Center
        };
        separator.Bind(
            TextBlock.ForegroundProperty,
            separator.GetResourceObservable("TextPrimaryBrush"));
        return separator;
    }

    /// @brief Creates a button that adjusts a countdown input by a fixed amount.
    /// @param text Button glyph.
    /// @param tooltipKey Localization key for the tooltip.
    /// @param input Input to adjust.
    /// @param adjustment Amount added to the input value.
    /// @return Configured adjustment button.
    private Button CreateTimerAdjustButton(
        string text,
        string tooltipKey,
        NumericUpDown input,
        int adjustment)
    {
        var button = new TimerAdjustButton(text, _state.T(tooltipKey))
        {
            Density = SidebarButtonDensity.Compact,
            Width = input.Width,
            Height = 24,
            Padding = new Thickness(0),
            IsEnabled = !_timerRunning
        };
        button.Click += (_, _) =>
        {
            if (_timerRunning)
                return;

            var value = (input.Value ?? 0) + adjustment;
            input.Value = Math.Clamp(value, input.Minimum, input.Maximum);
        };
        _timerAdjustButtons.Add(button);
        return button;
    }

    /// @brief Formats an elapsed time as hours, minutes, seconds, and hundredths.
    /// @param ts Elapsed time.
    /// @return Stopwatch display text.
    private static string FormatStopwatch(TimeSpan ts) =>
        $"{(int)ts.TotalHours:00}:{ts.Minutes:00}:{ts.Seconds:00}.{ts.Milliseconds / 10:00}";

    /// @brief Converts current countdown inputs to a duration.
    /// @return Duration represented by the hour, minute, and second fields.
    private TimeSpan GetTimerInputDuration()
    {
        return TimeSpan.FromHours((double)(_hourInput?.Value ?? 0))
               + TimeSpan.FromMinutes((double)(_minInput?.Value ?? 0))
               + TimeSpan.FromSeconds((double)(_secInput?.Value ?? 0));
    }

    /// @brief Copies the remaining countdown duration into its numeric inputs.
    private void SyncTimerInputs()
    {
        if (_hourInput != null)
            _hourInput.Value = (int)_remaining.TotalHours;
        if (_minInput != null)
            _minInput.Value = _remaining.Minutes;
        if (_secInput != null)
            _secInput.Value = _remaining.Seconds;
    }

    /// @brief Decrements the countdown or announces completion when it reaches zero.
    private void OnCountdownTick()
    {
        if (_remaining.TotalSeconds <= 1)
        {
            _remaining = TimeSpan.Zero;
            SyncTimerInputs();
            _countdownTimer.Stop();
            _timerRunning = false;
            SetTimerInputsEnabled(true);

            var title = _state.T("timer_done_title");
            var message = _state.T("timer_done_message");
            AppLib.Notifications.NodificationHelper.SendNotification(title, message, AppInfo.AppName);

            _showModal(SmallModal.CreateInfo(
                title,
                message,
                _state.T("btn_ok")));
            Rebuild();
            return;
        }

        _remaining -= TimeSpan.FromSeconds(1);
        SyncTimerInputs();
    }
}
