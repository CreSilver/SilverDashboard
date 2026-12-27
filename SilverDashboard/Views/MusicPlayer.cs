using System;
using AppLib.Buttons;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using SilverDashboard.Services;
using SilverDashboard.ViewModels;

namespace SilverDashboard.Views;

/// @brief Compact view over the shared music playback service.
public sealed class MusicPlayer : Border, IDisposable
{
    private readonly MusicPlaybackService _playback;
    private readonly TextBlock _trackTitle;
    private readonly TextBlock _unavailable;
    private readonly Slider _timeline;
    private readonly Ellipse _record;
    private bool _updatingTimeline;
    private bool _disposed;
    private double _angle;

    /// @brief Creates a music player control bound to the shared playback service.
    /// @param state Shared application state.
    /// @param framed Whether to draw the standard dashboard box frame and padding around the player.
    public MusicPlayer(AppState state, bool framed = true)
    {
        _playback = state.MusicPlayback;

        var title = UiHelpers.CreateText(state.T("music_widget_title"), 15, FontWeight.SemiBold);
        _trackTitle = UiHelpers.CreateText(string.Empty, 14, FontWeight.Medium);
        _unavailable = UiHelpers.CreateText(state.T("quickrunner_music_none_found"), 12, secondary: true);

        _record = new Ellipse
        {
            Width = 112,
            Height = 112,
            Fill = new SolidColorBrush(Color.Parse("#17171B")),
            Stroke = new SolidColorBrush(Color.Parse("#55555B")),
            StrokeThickness = 2,
            RenderTransformOrigin = new RelativePoint(0.5, 0.5, RelativeUnit.Relative),
            RenderTransform = new RotateTransform()
        };

        var disc = new Grid
        {
            Width = 112,
            Height = 112,
            Children =
            {
                _record,
                new Ellipse
                {
                    Width = 24,
                    Height = 24,
                    Fill = new SolidColorBrush(Color.Parse("#C64C42")),
                    Stroke = Brushes.White,
                    StrokeThickness = 1
                }
            }
        };

        _timeline = new Slider
        {
            Minimum = 0,
            Maximum = 1,
            Value = 0
        };
        _timeline.PropertyChanged += OnTimelineChanged;

        var shuffle = new StandardButton(state.T("music_shuffle"));
        var sequential = new StandardButton(state.T("music_sequential"));
        shuffle.Click += (_, _) => _playback.SetShuffle(true);
        sequential.Click += (_, _) => _playback.SetShuffle(false);

        var modes = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 5,
            Children = { shuffle, sequential }
        };

        var previous = new StandardButton("|◀");
        var play = new AllowButton(state.T("btn_start"));
        var pause = new StandardButton(state.T("btn_pause"));
        var next = new StandardButton("▶|");
        previous.Click += async (_, _) => await _playback.MoveAsync(-1);
        play.Click += async (_, _) => await _playback.PlayAsync();
        pause.Click += async (_, _) => await _playback.PauseAsync();
        next.Click += async (_, _) => await _playback.MoveAsync(1);

        var controls = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 5,
            Children = { previous, play, pause, next }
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
            Children = { disc, details }
        };
        Grid.SetColumn(details, 1);

        var panel = new StackPanel
        {
            Spacing = 8,
            Children = { title, content }
        };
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

    /// @brief Unsubscribes from playback and timeline events and releases the child tree.
    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        _playback.Changed -= OnPlaybackChanged;
        _timeline.PropertyChanged -= OnTimelineChanged;
        Child = null;
    }

    /// @brief Refreshes the view when the playback service state changes.
    private void OnPlaybackChanged(object? sender, EventArgs e) => UpdatePlaybackState();

    /// @brief Synchronizes track info, timeline position, and record rotation with playback state.
    private void UpdatePlaybackState()
    {
        if (_disposed)
            return;

        var hasTracks = _playback.Tracks.Count > 0;
        _unavailable.IsVisible = !hasTracks;
        _trackTitle.IsVisible = hasTracks;
        _timeline.IsVisible = hasTracks;
        if (!hasTracks)
        {
            _trackTitle.Text = string.Empty;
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

        if (_playback.IsPlaying && _record.RenderTransform is RotateTransform rotate)
        {
            _angle = (_angle + 2.5) % 360;
            rotate.Angle = _angle;
        }
    }

    /// @brief Seeks playback when the user moves the timeline slider.
    private void OnTimelineChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (!_disposed && !_updatingTimeline && e.Property == RangeBase.ValueProperty)
            _ = _playback.SeekAsync(TimeSpan.FromSeconds(_timeline.Value));
    }
}
