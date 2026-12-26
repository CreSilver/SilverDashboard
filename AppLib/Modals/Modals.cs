using System;
using Avalonia.Controls;

namespace AppLib.Modals;

/// @brief Base class for modal controls with shared open and close lifecycle.
/// @details Closing raises the Closed event once and releases event subscriptions.
public abstract class Modals : Border
{
    public string ModalTitle { get; protected set; } = string.Empty;
    public bool IsOpen { get; protected set; }

    public event EventHandler? Closed;

    /// @brief Makes the modal visible and marks it as open.
    public virtual void Open()
    {
        IsOpen = true;
        IsVisible = true;
    }

    /// @brief Hides the modal and raises its Closed event when it was open.
    public virtual void Close()
    {
        if (!IsOpen)
            return;

        IsOpen = false;
        IsVisible = false;
        var closedHandlers = Closed;
        try
        {
            closedHandlers?.Invoke(this, EventArgs.Empty);
        }
        finally
        {
            Closed = null;
        }
    }
}
