using System;
using AppLib.Buttons;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using SilverDashboard.Services;
using SilverDashboard.ViewModels;

namespace SilverDashboard.Views;

/// @brief Compact view over the shared music playback service.
public sealed class MusicPlayer : Border, IDisposable
{
    private const double DiscSize = 112;
    private const double SpinDegreesPerTick = 1.6;

    private readonly MusicPlaybackService _playback;
    private readonly AppState _state;
    private readonly TextBlock _trackTitle;
    private readonly TextBlock _unavailable;
    private readonly Slider _timeline;
    private readonly AllowButton _playPauseButton;
    private readonly StandardButton _shuffleButton;
    private readonly StandardButton _sequentialButton;
    private readonly Grid _rotatingDisc;
    private readonly RotateTransform _recordTransform = new();
    private readonly DispatcherTimer _spinTimer;
    private bool _showingPauseIcon;
    private bool _updatingTimeline;
    private bool _disposed;
    private double _angle;

    /// @brief Creates a music player control bound to the shared playback service.
    /// @param state Shared application state.
    /// @param framed Whether to draw the standard dashboard box frame and padding around the player.
    /// @param showTitle Whether to render the widget title header.
    /// @param manageButtonText Optional label for a header action button.
    /// @param onManage Optional callback invoked when the header action button is clicked.
    public MusicPlayer(
        AppState state,
        bool framed = true,
        bool showTitle = true,
        string? manageButtonText = null,
        Action? onManage = null)
    {
        _state = state;
        _playback = state.MusicPlayback;

        _spinTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(33)
        };
        _spinTimer.Tick += OnSpinTick;

        _trackTitle = UiHelpers.CreateText(string.Empty, 14, FontWeight.Medium);
        _unavailable = UiHelpers.CreateText(state.T("quickrunner_music_none_found"), 12, secondary: true);

        _rotatingDisc = BuildVinylDisc();
        var discShadow = new Ellipse
        {
            Width = DiscSize,
            Height = DiscSize,
            Fill = new SolidColorBrush(Color.Parse("#1A1A1E")),
            IsHitTestVisible = false,
            Effect = new DropShadowEffect
            {
                BlurRadius = 10,
                OffsetX = 0,
                OffsetY = 3,
                Opacity = 0.35,
                Color = Colors.Black
            }
        };
        var discContainer = new Grid
        {
            Width = DiscSize,
            Height = DiscSize,
            Children =
            {
                discShadow,
                _rotatingDisc
            }
        };

        _timeline = new Slider
        {
            Minimum = 0,
            Maximum = 1,
            Value = 0
        };
        _timeline.PropertyChanged += OnTimelineChanged;

        _shuffleButton = new StandardButton(state.T("music_shuffle"));
        _sequentialButton = new StandardButton(state.T("music_sequential"));
        _shuffleButton.Click += (_, _) => _playback.SetShuffle(true);
        _sequentialButton.Click += (_, _) => _playback.SetShuffle(false);

        var modes = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 5,
            Children = { _shuffleButton, _sequentialButton }
        };

        var previous = new StandardButton(string.Empty)
        {
            Width = 36,
            Height = 32,
            Padding = new Thickness(6)
        };
        previous.SetIconControl(AppIconService.CreateImage("next", 16, rotation: 180));
        previous.Click += async (_, _) => await _playback.MoveAsync(-1);

        _playPauseButton = new AllowButton(string.Empty)
        {
            Width = 42,
            Height = 32,
            Padding = new Thickness(6)
        };
        _playPauseButton.SetIconControl(AppIconService.CreateImage("play", 16));
        ToolTip.SetTip(_playPauseButton, state.T("btn_start"));
        _playPauseButton.Click += async (_, _) =>
        {
            if (_playback.IsPlaying)
                await _playback.PauseAsync();
            else
                await _playback.PlayAsync();
        };

        var next = new StandardButton(string.Empty)
        {
            Width = 36,
            Height = 32,
            Padding = new Thickness(6)
        };
        next.SetIconControl(AppIconService.CreateImage("next", 16));
        next.Click += async (_, _) => await _playback.MoveAsync(1);

        var controls = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 5,
            Children = { previous, _playPauseButton, next }
        };

        var details = new StackPanel
        {
            Spacing = 7,
            Children = { _trackTitle, _timeline, modes, controls, _unavailable }
        };

        var content = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,*"),
            ColumnSpacing = 16,
            Children = { discContainer, details }
        };
        Grid.SetColumn(details, 1);

        var panel = new StackPanel
        {
            Spacing = 8
        };

        if (showTitle)
        {
            var title = UiHelpers.CreateText(state.T("music_widget_title"), 15, FontWeight.SemiBold);
            if (!string.IsNullOrEmpty(manageButtonText) && onManage != null)
            {
                title.VerticalAlignment = VerticalAlignment.Center;
                DockPanel.SetDock(title, Dock.Left);

                var manageBtn = new StandardButton(manageButtonText)
                {
                    Padding = new Thickness(8, 4)
                };
                manageBtn.Click += (_, _) => onManage();
                DockPanel.SetDock(manageBtn, Dock.Right);

                var headerDock = new DockPanel
                {
                    LastChildFill = false,
                    Children = { title, manageBtn }
                };

                var divider = new Border
                {
                    Height = 2,
                    Margin = new Thickness(0, 2)
                };
                divider.Bind(Border.BackgroundProperty, divider.GetResourceObservable("BorderSubtleBrush"));

                panel.Children.Add(headerDock);
                panel.Children.Add(divider);
            }
            else
            {
                panel.Children.Add(title);
            }
        }

        panel.Children.Add(content);
        Child = panel;

        if (framed)
        {
            CornerRadius = new CornerRadius(8);
            BorderThickness = new Thickness(2);
            Padding = new Thickness(16);
            this.Bind(BackgroundProperty, this.GetResourceObservable("BgElevatedBrush"));
            this.Bind(BorderBrushProperty, this.GetResourceObservable("BorderSubtleBrush"));
        }
        else
        {
            BorderThickness = new Thickness(0);
            Padding = new Thickness(0);
            Background = Brushes.Transparent;
            BorderBrush = Brushes.Transparent;
        }

        _playback.Changed += OnPlaybackChanged;
        UpdatePlaybackState();
    }

    /// @brief Unsubscribes from playback and timer events and releases the child tree.
    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        _spinTimer.Stop();
        _spinTimer.Tick -= OnSpinTick;
        _playback.Changed -= OnPlaybackChanged;
        _timeline.PropertyChanged -= OnTimelineChanged;
        Child = null;
    }

    /// @brief Builds the minimal rotating vinyl record with two subtle grooves, center label, and spindle hole.
    /// @return Grid containing the rotating vinyl disc layers.
    private Grid BuildVinylDisc()
    {
        var disc = new Grid
        {
            Width = DiscSize,
            Height = DiscSize,
            RenderTransformOrigin = new RelativePoint(0.5, 0.5, RelativeUnit.Relative),
            RenderTransform = _recordTransform
        };

        disc.Children.Add(new Ellipse
        {
            Width = DiscSize,
            Height = DiscSize,
            Fill = new SolidColorBrush(Color.Parse("#1A1A1E")),
            Stroke = new SolidColorBrush(Color.Parse("#3A3A42")),
            StrokeThickness = 1.5
        });

        double[] grooveDiameters = [88, 66];
        foreach (var diameter in grooveDiameters)
        {
            disc.Children.Add(new Ellipse
            {
                Width = diameter,
                Height = diameter,
                Stroke = new SolidColorBrush(Color.FromArgb(30, 255, 255, 255)),
                StrokeThickness = 1,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            });
        }

        // Center label
        disc.Children.Add(new Ellipse
        {
            Width = 34,
            Height = 34,
            Fill = new SolidColorBrush(Color.Parse("#B94B42")),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        });

        // Rotating note icon in the center of the label
        var noteIcon = AppIconService.CreateImage("note", 18);
        noteIcon.SetIconTint(new SolidColorBrush(Color.FromArgb(235, 255, 255, 255)));
        disc.Children.Add(noteIcon);

        return disc;
    }

    /// @brief Advances the vinyl rotation angle while playback is active.
    private void OnSpinTick(object? sender, EventArgs e)
    {
        if (_disposed || !_playback.IsPlaying)
        {
            _spinTimer.Stop();
            return;
        }

        _angle = (_angle + SpinDegreesPerTick) % 360;
        _recordTransform.Angle = _angle;
    }

    /// @brief Refreshes the view when the playback service state changes.
    private void OnPlaybackChanged(object? sender, EventArgs e) => UpdatePlaybackState();

    /// @brief Synchronizes track info, timeline position, and record spinning state with playback state.
    private void UpdatePlaybackState()
    {
        if (_disposed)
            return;

        var hasTracks = _playback.Tracks.Count > 0;
        _unavailable.IsVisible = !hasTracks;
        _trackTitle.IsVisible = hasTracks;
        _timeline.IsVisible = hasTracks;

        var isShuffle = _playback.ShuffleEnabled;
        _shuffleButton.IsActive = isShuffle;
        _shuffleButton.Opacity = isShuffle ? 1.0 : 0.7;
        _sequentialButton.IsActive = !isShuffle;
        _sequentialButton.Opacity = !isShuffle ? 1.0 : 0.7;

        var shouldShowPause = hasTracks && _playback.IsPlaying;
        if (_showingPauseIcon != shouldShowPause)
        {
            _showingPauseIcon = shouldShowPause;
            _playPauseButton.SetIconControl(AppIconService.CreateImage(shouldShowPause ? "pause" : "play", 16));
            ToolTip.SetTip(_playPauseButton, _state.T(shouldShowPause ? "btn_pause" : "btn_start"));
        }

        if (!hasTracks)
        {
            _trackTitle.Text = string.Empty;
            _spinTimer.Stop();
            return;
        }

        _trackTitle.Text = _playback.CurrentTrackName;
        if (_playback.Duration > TimeSpan.Zero)
        {
            _updatingTimeline = true;
            _timeline.Maximum = _playback.Duration.TotalSeconds;
            _timeline.Value = Math.Min(_playback.Position.TotalSeconds, _timeline.Maximum);
            _updatingTimeline = false;
        }

        if (_playback.IsPlaying)
        {
            if (!_spinTimer.IsEnabled)
                _spinTimer.Start();
        }
        else if (_spinTimer.IsEnabled)
        {
            _spinTimer.Stop();
        }
    }

    /// @brief Seeks playback when the user moves the timeline slider.
    private void OnTimelineChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (!_disposed && !_updatingTimeline && e.Property == RangeBase.ValueProperty)
            _ = _playback.SeekAsync(TimeSpan.FromSeconds(_timeline.Value));
    }
}
