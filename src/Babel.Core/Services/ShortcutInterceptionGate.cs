namespace Babel.Core.Services;

/// <summary>
/// Centralizes the predicate for whether global keyboard, mouse, and controller shortcuts should be intercepted.
/// </summary>
public static class ShortcutInterceptionGate
{
    /// <summary>
    /// Returns true only when shortcuts should be intercepted:
    /// never while a shortcut recorder is active, and otherwise only when the radial dialer preview is open
    /// or both the game IPC pipe is connected and the game window is focused.
    /// </summary>
    public static bool ShouldIntercept(
        bool isPipeConnected,
        bool isGameFocused,
        bool isDialerPreviewOpen = false,
        bool isShortcutRecorderActive = false)
    {
        if (isShortcutRecorderActive) return false;
        return isDialerPreviewOpen || (isPipeConnected && isGameFocused);
    }

    /// <summary>
    /// Determines whether the given foreground window process ID belongs to the target game process.
    /// Uses an O(1) integer comparison when <paramref name="targetGameProcessId"/> is known,
    /// falling back to <paramref name="fallbackProcessNameCheck"/> only if the target PID is unavailable.
    /// </summary>
    public static bool IsForegroundProcessGame(
        uint foregroundProcessId,
        int? targetGameProcessId,
        Func<uint, bool>? fallbackProcessNameCheck = null)
    {
        if (foregroundProcessId == 0) return false;

        if (targetGameProcessId.HasValue && targetGameProcessId.Value > 0)
        {
            return foregroundProcessId == (uint)targetGameProcessId.Value;
        }

        return fallbackProcessNameCheck?.Invoke(foregroundProcessId) ?? false;
    }
}
