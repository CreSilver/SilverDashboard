using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace AppLib.DragAndDrop;

/// @brief Connects pointer gestures on a control to Avalonia drag-and-drop operations.
/// @details Supports handle, long-press, and movement-threshold activation and optionally coordinates a preview.
public sealed class DragDropSource : IDisposable
{
    private readonly Control _source;
    private readonly Control _activationControl;
    private readonly Func<DataTransfer> _createData;
    private readonly DragDropEffects _effects;
    private readonly DragDropActivationMode _activationMode;
    private readonly double _movementThreshold;
    private readonly Func<PointerPressedEventArgs, bool>? _canStart;
    private readonly DispatcherTimer? _holdTimer;
    private readonly DragDropPreview? _preview;
    private readonly Action<DragDropEffects>? _onCompleted;

    private PointerPressedEventArgs? _pressEvent;
    private IPointer? _pointer;
    private Point _pressPosition;
    private bool _disposed;
    private bool _dragStarted;

    /// @brief Initializes the source and attaches the required pointer handlers.
    private DragDropSource(
        Control source,
        Control activationControl,
        Func<DataTransfer> createData,
        DragDropEffects effects,
        DragDropActivationMode activationMode,
        TimeSpan holdDuration,
        double movementThreshold,
        Func<PointerPressedEventArgs, bool>? canStart,
        DragDropPreview? preview,
        Action<DragDropEffects>? onCompleted)
    {
        _source = source;
        _activationControl = activationControl;
        _createData = createData;
        _effects = effects;
        _activationMode = activationMode;
        _movementThreshold = movementThreshold;
        _canStart = canStart;
        _preview = preview;
        _onCompleted = onCompleted;

        if (_activationMode != DragDropActivationMode.Handle)
        {
            _activationControl.AddHandler(
                InputElement.PointerMovedEvent,
                OnPointerMoved,
                RoutingStrategies.Bubble,
                handledEventsToo: true);
            _activationControl.AddHandler(
                InputElement.PointerReleasedEvent,
                OnPointerReleased,
                RoutingStrategies.Bubble,
                handledEventsToo: true);
            _activationControl.AddHandler(
                InputElement.PointerCaptureLostEvent,
                OnPointerCaptureLost,
                RoutingStrategies.Bubble,
                handledEventsToo: true);

            if (_activationMode == DragDropActivationMode.LongPress)
            {
                _holdTimer = new DispatcherTimer { Interval = holdDuration };
                _holdTimer.Tick += OnHoldTimerTick;
            }
        }

        _activationControl.AddHandler(
            InputElement.PointerPressedEvent,
            OnPointerPressed,
            RoutingStrategies.Bubble,
            handledEventsToo: true);
    }

    /// @brief Attaches drag activation behavior to a source control.
    /// @param source Control whose data is dragged.
    /// @param createData Factory for the drag data transfer.
    /// @param effects Drag effects allowed by the operation.
    /// @param activationMode Gesture that activates dragging.
    /// @param handle Optional handle control used with handle activation.
    /// @param holdDuration Required hold time for long-press activation.
    /// @param movementThreshold Pointer movement in device-independent pixels before activation or cancellation.
    /// @param canStart Optional predicate that can reject a press as a drag start.
    /// @param preview Optional visual preview shown during dragging.
    /// @param onCompleted Optional callback invoked when a drag operation completes with an effect.
    /// @return A disposable registration that owns the attached event handlers.
    /// @throws ArgumentNullException If source or createData is null.
    /// @throws ArgumentOutOfRangeException If a configured duration or movement threshold is negative or invalid.
    public static DragDropSource Attach(
        Control source,
        Func<DataTransfer> createData,
        DragDropEffects effects,
        DragDropActivationMode activationMode,
        Control? handle = null,
        TimeSpan? holdDuration = null,
        double movementThreshold = 8,
        Func<PointerPressedEventArgs, bool>? canStart = null,
        DragDropPreview? preview = null,
        Action<DragDropEffects>? onCompleted = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(createData);

        var duration = holdDuration ?? TimeSpan.FromSeconds(1.5);
        if (activationMode == DragDropActivationMode.LongPress && duration <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(holdDuration), "Long-press duration must be positive.");
        if (movementThreshold < 0)
            throw new ArgumentOutOfRangeException(nameof(movementThreshold), "Movement threshold cannot be negative.");

        var activationControl = activationMode == DragDropActivationMode.Handle
            ? handle ?? source
            : source;

        return new DragDropSource(
            source,
            activationControl,
            createData,
            effects,
            activationMode,
            duration,
            movementThreshold,
            canStart,
            preview,
            onCompleted);
    }

    /// @brief Detaches pointer handlers and stops the long-press timer.
    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        _activationControl.RemoveHandler(InputElement.PointerPressedEvent, OnPointerPressed);
        _activationControl.RemoveHandler(InputElement.PointerMovedEvent, OnPointerMoved);
        _activationControl.RemoveHandler(InputElement.PointerReleasedEvent, OnPointerReleased);
        _activationControl.RemoveHandler(InputElement.PointerCaptureLostEvent, OnPointerCaptureLost);

        if (_holdTimer != null)
        {
            _holdTimer.Stop();
            _holdTimer.Tick -= OnHoldTimerTick;
        }

        ResetPress();
    }

    /// @brief Records an eligible left-button press and starts the selected activation process.
    private async void OnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (_disposed ||
            _dragStarted ||
            !e.GetCurrentPoint(_activationControl).Properties.IsLeftButtonPressed ||
            _canStart?.Invoke(e) == false)
            return;

        _pressEvent = e;
        _pointer = e.Pointer;
        _pressPosition = e.GetPosition(_activationControl);

        if (_activationMode == DragDropActivationMode.Handle)
        {
            await StartDragAsync(e);
            return;
        }

        _holdTimer?.Start();
    }

    /// @brief Starts a drag gesture or cancels a pending long press after sufficient movement.
    private async void OnPointerMoved(object? sender, PointerEventArgs e)
    {
        if (_disposed || _dragStarted || _pointer != e.Pointer || _pressEvent == null)
            return;

        var position = e.GetPosition(_activationControl);
        var dx = position.X - _pressPosition.X;
        var dy = position.Y - _pressPosition.Y;
        if (dx * dx + dy * dy > _movementThreshold * _movementThreshold)
        {
            if (_activationMode == DragDropActivationMode.DragGesture)
                await StartDragAsync(_pressEvent);
            else
                ResetPress();
        }
    }

    /// @brief Cancels pending activation when the tracked pointer is released.
    private void OnPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (_pointer == e.Pointer)
            ResetPress();
    }

    /// @brief Clears pending activation after pointer capture is lost.
    private void OnPointerCaptureLost(object? sender, PointerCaptureLostEventArgs e)
    {
        ResetPress();
    }

    /// @brief Starts a drag after the configured long-press interval elapses.
    private async void OnHoldTimerTick(object? sender, EventArgs e)
    {
        _holdTimer!.Stop();
        var pressEvent = _pressEvent;
        if (_disposed || pressEvent == null || _dragStarted)
            return;

        await StartDragAsync(pressEvent);
    }

    /// @brief Runs the drag operation and restores source and preview state afterward.
    /// @param e Pointer press that activated the drag.
    private async System.Threading.Tasks.Task StartDragAsync(PointerPressedEventArgs e)
    {
        _dragStarted = true;
        _holdTimer?.Stop();
        var originalOpacity = _source.Opacity;
        var originalHitTestVisible = _source.IsHitTestVisible;
        try
        {
            _preview?.Show(_source, e);
            if (_preview != null)
            {
                _source.Opacity = 0.35;
                _source.IsHitTestVisible = false;
            }
            var completedEffects = await DragDrop.DoDragDropAsync(e, _createData(), _effects);
            if (completedEffects != DragDropEffects.None)
                _onCompleted?.Invoke(completedEffects);
        }
        finally
        {
            _source.Opacity = originalOpacity;
            _source.IsHitTestVisible = originalHitTestVisible;
            _preview?.Hide();
            _dragStarted = false;
            ResetPress();
        }
    }

    /// @brief Stops the hold timer and clears the tracked press and pointer.
    private void ResetPress()
    {
        _holdTimer?.Stop();
        _pressEvent = null;
        _pointer = null;
    }
}
