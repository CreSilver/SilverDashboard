using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Threading;
using SilverDashboard.Core;
using SilverDashboard.Models;

namespace SilverDashboard.Services;

/// <summary>Shares one non-blocking playlist and audio device across Quick Runner and the dashboard.</summary>
public sealed class MusicPlaybackService : IDisposable
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(300) };
    private readonly Random _random = new();
    private List<string> _tracks = new();
    private DashboardAudioControl? _player;
    private int _index;
    private int _previousIndex = -1;
    private int _busy;
    private int _moving;
    private bool _shuffle;
    private bool _userPaused;
    private bool _wasPlaying;
    private bool _disposed;

    public event EventHandler? Changed;
    public IReadOnlyList<string> Tracks => _tracks;
    public string? CurrentTrackPath => _player?.Source ?? (_tracks.Count > _index ? _tracks[_index] : null);
    public string CurrentTrackName => CurrentTrackPath == null ? string.Empty : Path.GetFileNameWithoutExtension(CurrentTrackPath);
    public bool IsPlaying { get; private set; }
    public TimeSpan Position { get; private set; }
    public TimeSpan Duration { get; private set; }
    public bool ShuffleEnabled => _shuffle;

    public MusicPlaybackService() { _timer.Tick += OnTimerTick; }

    public async Task SetSourcesAsync(IEnumerable<MusicPinItem> sources)
    {
        var snapshot = sources.Where(source => source.IsPinned).ToList();
        var found = snapshot.Count == 0
            ? new List<string>()
            : await Task.Run(() =>
            {
                var tracks = new List<string>();
                foreach (var item in snapshot)
                {
                    try
                    {
                        if (item.IsFolder && Directory.Exists(item.Path))
                            tracks.AddRange(Directory.EnumerateFiles(item.Path, "*", SearchOption.AllDirectories)
                                .Where(IsAudioFile).OrderBy(path => path, StringComparer.OrdinalIgnoreCase));
                        else if (File.Exists(item.Path) && IsAudioFile(item.Path))
                            tracks.Add(item.Path);
                    }
                    catch (Exception ex)
                    {
                        ErrorHandlerReport("AUDIO_LOAD", ex.Message, item.Path);
                    }
                }
                return tracks.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            });

        await _gate.WaitAsync();
        try
        {
            var current = _player?.Source;
            _tracks = found;
            var currentIndex = current == null ? -1 : _tracks.FindIndex(path => string.Equals(path, current, StringComparison.OrdinalIgnoreCase));
            if (currentIndex >= 0) _index = currentIndex;
            else
            {
                _index = Math.Clamp(_index, 0, Math.Max(0, _tracks.Count - 1));
                if (_player != null)
                {
                    var player = _player;
                    _player = null;
                    _timer.Stop();
                    IsPlaying = false;
                    Position = Duration = TimeSpan.Zero;
                    await Task.Run(player.Dispose);
                }
            }
        }
        finally { _gate.Release(); }
        NotifyChanged();
    }

    public void SetShuffle(bool enabled) { _shuffle = enabled; NotifyChanged(); }

    public async Task PlayAsync()
    {
        await _gate.WaitAsync();
        try
        {
            if (_tracks.Count == 0) return;
            var path = _tracks[_index];
            if (_player == null || !string.Equals(_player.Source, path, StringComparison.OrdinalIgnoreCase))
            {
                var previous = _player;
                _player = null;
                if (previous != null) await Task.Run(previous.Dispose);
                _player = await Task.Run(() => DashboardAudioControl.Load(path));
            }
            if (_player is { } player)
            {
                _userPaused = false;
                await Task.Run(player.Play);
                IsPlaying = true;
                _wasPlaying = true;
                _timer.Start();
            }
        }
        finally { _gate.Release(); }
        NotifyChanged();
    }

    public async Task PauseAsync()
    {
        await _gate.WaitAsync();
        try
        {
            _userPaused = true;
            _wasPlaying = false;
            IsPlaying = false;
            _timer.Stop();
            if (_player is { } player) await Task.Run(player.Pause);
        }
        finally { _gate.Release(); }
        NotifyChanged();
    }

    public async Task SeekAsync(TimeSpan position)
    {
        await _gate.WaitAsync();
        try { if (_player is { } player) await Task.Run(() => player.TrySeek(position)); }
        finally { _gate.Release(); }
        NotifyChanged();
    }

    public async Task MoveAsync(int direction)
    {
        if (Interlocked.Exchange(ref _moving, 1) != 0) return;
        try
        {
            await _gate.WaitAsync();
            try
            {
                if (_tracks.Count == 0) return;
                var current = _index;
                if (_shuffle && direction > 0 && _tracks.Count > 1)
                {
                    do { _index = _random.Next(_tracks.Count); } while (_index == current);
                    _previousIndex = current;
                }
                else if (_shuffle && direction < 0 && _previousIndex >= 0)
                {
                    _index = _previousIndex;
                    _previousIndex = current;
                }
                else _index = (_index + direction + _tracks.Count) % _tracks.Count;

                var player = _player;
                _player = null;
                _timer.Stop();
                _userPaused = false;
                _wasPlaying = false;
                IsPlaying = false;
                Position = Duration = TimeSpan.Zero;
                if (player != null) await Task.Run(player.Dispose);
            }
            finally { _gate.Release(); }
            await PlayAsync();
        }
        finally { Interlocked.Exchange(ref _moving, 0); }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _timer.Stop();
        _timer.Tick -= OnTimerTick;
        var player = _player;
        _player = null;
        if (player != null) _ = Task.Run(player.Dispose);
    }

    private async void OnTimerTick(object? sender, EventArgs e)
    {
        if (_disposed || _player == null || Interlocked.Exchange(ref _busy, 1) != 0) return;
        try
        {
            TimeSpan position;
            TimeSpan duration;
            bool playing;
            await _gate.WaitAsync();
            try
            {
                var player = _player;
                if (player == null) return;
                (position, duration, playing) = await Task.Run(() => (player.Position, player.Duration, player.IsPlaying));
            }
            finally { _gate.Release(); }
            Position = position;
            Duration = duration;
            IsPlaying = playing;
            var reachedEnd = duration > TimeSpan.Zero && position >= duration - TimeSpan.FromMilliseconds(350);
            var stoppedNaturally = _wasPlaying && !playing && !_userPaused;
            _wasPlaying = playing;
            NotifyChanged();
            if (!playing && !_userPaused && (reachedEnd || stoppedNaturally) && Interlocked.CompareExchange(ref _moving, 0, 0) == 0)
                await MoveAsync(1);
        }
        catch (Exception ex) { ErrorHandlerReport("AUDIO_PLAYBACK", ex.Message); }
        finally { Interlocked.Exchange(ref _busy, 0); }
    }

    private static bool IsAudioFile(string path) => Path.GetExtension(path).ToLowerInvariant() is ".wav" or ".mp3" or ".flac" or ".ogg";

    private void NotifyChanged()
    {
        if (_disposed) return;
        if (Dispatcher.UIThread.CheckAccess()) Changed?.Invoke(this, EventArgs.Empty);
        else Dispatcher.UIThread.Post(() => { if (!_disposed) Changed?.Invoke(this, EventArgs.Empty); });
    }

    private static void ErrorHandlerReport(string code, string details, string? location = null)
    {
        if (Dispatcher.UIThread.CheckAccess()) ErrorHandler.ShowError(code, details, location);
        else Dispatcher.UIThread.Post(() => ErrorHandler.ShowError(code, details, location));
    }
}
