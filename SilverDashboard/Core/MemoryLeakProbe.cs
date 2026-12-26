using System;
using System.Threading;

namespace SilverDashboard.Core;

/// @brief Tracks a target through shutdown and checks whether it becomes collectible.
/// @details Holds only a weak reference so the probe itself does not keep the target alive.
public sealed class MemoryLeakProbe
{
    private readonly WeakReference _reference;
    private readonly string _name;
    private readonly string? _location;
    private bool _shutdown;

    /// @brief Creates a probe for a target object and its diagnostic identity.
    /// @param target Object whose lifetime is monitored.
    /// @param name Human-readable name used in diagnostics.
    /// @param location Optional source location included in diagnostics.
    internal MemoryLeakProbe(object target, string name, string? location)
    {
        _reference = new WeakReference(target);
        _name = name;
        _location = location;
    }

    /// @brief Marks the target as having completed its shutdown sequence.
    public void MarkShutdown() => _shutdown = true;

    // Verify only after shutdown and after every owner has released its strong reference.
    /// @brief Forces bounded garbage-collection attempts and reports whether the target was released.
    /// @param maxCollectionAttempts Maximum number of collection cycles to perform.
    /// @return True when the target is no longer reachable; otherwise, false.
    /// @throws ArgumentOutOfRangeException If maxCollectionAttempts is less than one.
    public bool VerifyReleased(int maxCollectionAttempts = 3)
    {
        if (maxCollectionAttempts < 1)
            throw new ArgumentOutOfRangeException(nameof(maxCollectionAttempts));

        if (!_shutdown)
        {
            ErrorHandler.ShowError(
                "MEMORY_LEAK",
                $"'{_name}' was checked before its shutdown was marked complete.",
                _location);
            return false;
        }

        for (var attempt = 0; attempt < maxCollectionAttempts; attempt++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();

            if (!_reference.IsAlive)
                return true;

            Thread.Sleep(20);
        }

        ErrorHandler.ShowError(
            "MEMORY_LEAK",
            $"'{_name}' is still reachable after {maxCollectionAttempts} collection attempts.",
            _location);
        return false;
    }
}

/// @brief Creates memory-leak probes for application objects.
public static class MemoryLeakDiagnostics
{
    /// @brief Starts tracking an object without retaining a strong reference to it.
    /// @param target Object whose lifetime is monitored.
    /// @param name Human-readable name used in diagnostics.
    /// @param location Optional source location included in diagnostics.
    /// @return Probe used to mark shutdown and verify release.
    /// @throws ArgumentNullException If target is null.
    /// @throws ArgumentException If name is null, empty, or whitespace.
    public static MemoryLeakProbe Track(object target, string name, string? location = null)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return new MemoryLeakProbe(target, name, location);
    }
}
