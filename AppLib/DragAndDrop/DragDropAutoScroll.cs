using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace AppLib.DragAndDrop;

/// @brief Automatically scrolls a ScrollViewer when a drag pointer hovers near its top or bottom edge.
public sealed class DragDropAutoScroll : IDisposable
{
    private readonly ScrollViewer _scrollViewer;
    private readonly string? _dataKeyPrefix;
    private readonly double _edgeSize;
    private readonly double _maxStep;
    private readonly DispatcherTimer _timer;

    private double _scrollDeltaY;
    private bool _disposed;

    private DragDropAutoScroll(
        ScrollViewer scrollViewer,
        string? dataKeyPrefix,
        double edgeSize,
        double maxStep)
    {
        _scrollViewer = scrollViewer;
        _dataKeyPrefix = dataKeyPrefix;
        _edgeSize = edgeSize;
        _maxStep = maxStep;

        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
        _timer.Tick += OnTimerTick;

        _scrollViewer.AddHandler(
            DragDrop.DragOverEvent,
            OnDragOver,
            RoutingStrategies.Tunnel | RoutingStrategies.Bubble,
            handledEventsToo: true);
        _scrollViewer.AddHandler(
            DragDrop.DragLeaveEvent,
            OnDragLeave,
            RoutingStrategies.Bubble,
            handledEventsToo: true);
        _scrollViewer.AddHandler(
            DragDrop.DropEvent,
            OnDrop,
            RoutingStrategies.Tunnel | RoutingStrategies.Bubble,
            handledEventsToo: true);
    }

    /// @brief Attaches edge auto-scrolling during drag-and-drop to a ScrollViewer.
    /// @param scrollViewer ScrollViewer to scroll during drag operations.
    /// @param dataKeyPrefix Optional text payload prefix required to activate scrolling.
    /// @param edgeSize Distance in DIPs from top/bottom edge that triggers scrolling.
    /// @param maxStep Maximum scroll step per tick in DIPs.
    /// @return Disposable registration that detaches handlers and stops the scroll timer.
    public static DragDropAutoScroll Attach(
        ScrollViewer scrollViewer,
        string? dataKeyPrefix = null,
        double edgeSize = 56,
        double maxStep = 14)
    {
        ArgumentNullException.ThrowIfNull(scrollViewer);
        return new DragDropAutoScroll(scrollViewer, dataKeyPrefix, edgeSize, maxStep);
    }

    /// @brief Stops active auto-scrolling and detaches event handlers.
    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        StopScrolling();
        _timer.Tick -= OnTimerTick;
        _scrollViewer.RemoveHandler(DragDrop.DragOverEvent, OnDragOver);
        _scrollViewer.RemoveHandler(DragDrop.DragLeaveEvent, OnDragLeave);
        _scrollViewer.RemoveHandler(DragDrop.DropEvent, OnDrop);
    }

    /// @brief Evaluates pointer proximity to the top or bottom edge during drag-over.
    private void OnDragOver(object? sender, DragEventArgs e)
    {
        if (_disposed)
            return;

        if (_dataKeyPrefix != null)
        {
            var payload = e.DataTransfer.TryGetValue(DataFormat.Text);
            if (payload?.StartsWith(_dataKeyPrefix, StringComparison.Ordinal) != true)
            {
                StopScrolling();
                return;
            }
        }

        var height = _scrollViewer.Bounds.Height;
        if (height <= 0)
        {
            StopScrolling();
            return;
        }

        var y = e.GetPosition(_scrollViewer).Y;
        var effectiveEdge = Math.Min(_edgeSize, height * 0.25);
        if (effectiveEdge <= 0)
        {
            StopScrolling();
            return;
        }

        if (y >= 0 && y < effectiveEdge)
        {
            var ratio = (effectiveEdge - y) / effectiveEdge;
            _scrollDeltaY = -Math.Max(2, ratio * _maxStep);
            if (!_timer.IsEnabled)
                _timer.Start();
            return;
        }

        if (y > height - effectiveEdge && y <= height)
        {
            var ratio = (y - (height - effectiveEdge)) / effectiveEdge;
            _scrollDeltaY = Math.Max(2, ratio * _maxStep);
            if (!_timer.IsEnabled)
                _timer.Start();
            return;
        }

        StopScrolling();
    }

    /// @brief Stops scrolling when the drag pointer leaves the ScrollViewer.
    private void OnDragLeave(object? sender, DragEventArgs e)
    {
        if (ReferenceEquals(e.Source, _scrollViewer))
            StopScrolling();
    }

    /// @brief Stops scrolling when the drag operation drops.
    private void OnDrop(object? sender, DragEventArgs e)
    {
        StopScrolling();
    }

    /// @brief Advances the ScrollViewer vertical offset while the pointer stays in an edge zone.
    private void OnTimerTick(object? sender, EventArgs e)
    {
        if (_disposed || _scrollDeltaY == 0)
        {
            StopScrolling();
            return;
        }

        var maxOffsetY = Math.Max(0, _scrollViewer.Extent.Height - _scrollViewer.Viewport.Height);
        if (maxOffsetY <= 0)
        {
            StopScrolling();
            return;
        }

        var nextY = Math.Clamp(_scrollViewer.Offset.Y + _scrollDeltaY, 0, maxOffsetY);
        if (Math.Abs(nextY - _scrollViewer.Offset.Y) > 0.01)
            _scrollViewer.Offset = new Vector(_scrollViewer.Offset.X, nextY);
    }

    /// @brief Resets scroll velocity and stops the auto-scroll timer.
    private void StopScrolling()
    {
        _scrollDeltaY = 0;
        _timer.Stop();
    }
}
