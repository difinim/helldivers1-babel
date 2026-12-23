using System;
using Babel.Core.Models;

namespace Babel.Core.Services;

public readonly record struct ControllerDialerAction(
    bool ToggleOrBack,
    bool HighlightChanged,
    RadialSliceDirection? HighlightedDirection,
    RadialSliceDirection? SelectedDirection,
    bool InstantDismiss = false)
{
    public static readonly ControllerDialerAction None = new(false, false, null, null, false);
}

/// <summary>
/// Pure, deterministic state machine that translates XInput controller samples
/// into Radial Dialer toggle/back, slice highlight, and release-to-select actions.
/// </summary>
public class RadialDialerControllerLogic
{
    public const ushort ButtonA = 0x1000;          // XINPUT_GAMEPAD_A
    public const ushort ButtonB = 0x2000;          // XINPUT_GAMEPAD_B
    public const ushort ButtonLeftThumb = 0x0040;  // XINPUT_GAMEPAD_LEFT_THUMB (L3)
    public const ushort ButtonRightThumb = 0x0080; // XINPUT_GAMEPAD_RIGHT_THUMB (R3)
    public const ushort ComboAL3Mask = ButtonA | ButtonLeftThumb;
    public const ushort ComboAR3Mask = ButtonA | ButtonRightThumb;

    public const double DefaultEngageThreshold = 0.60;
    public const double DefaultReleaseThreshold = 0.25;
    public const double DefaultAngularHysteresisDeg = 5.0;
    public const long DefaultStickLockoutMs = 150;
    public const long DefaultComboCooldownMs = 150;

    private readonly double _engageThreshold;
    private readonly double _releaseThreshold;
    private readonly long _stickLockoutMs;
    private readonly long _comboCooldownMs;

    private bool _wasComboDown;
    private bool _wasButtonBDown;
    private long _lastComboTimeMs = long.MinValue;
    private long _ignoreStickUntilMs = long.MinValue;
    private RadialSliceDirection? _highlightedDirection;

    public ControllerTriggerCombo TriggerCombo { get; set; } = ControllerTriggerCombo.APlusL3;

    public RadialSliceDirection? CurrentHighlightedDirection => _highlightedDirection;

    public RadialDialerControllerLogic(
        ControllerTriggerCombo triggerCombo = ControllerTriggerCombo.APlusL3,
        double engageThreshold = DefaultEngageThreshold,
        double releaseThreshold = DefaultReleaseThreshold,
        long stickLockoutMs = DefaultStickLockoutMs,
        long comboCooldownMs = DefaultComboCooldownMs)
    {
        TriggerCombo = triggerCombo;
        _engageThreshold = engageThreshold;
        _releaseThreshold = releaseThreshold;
        _stickLockoutMs = stickLockoutMs;
        _comboCooldownMs = comboCooldownMs;
    }

    public static string GetComboLabel(ControllerTriggerCombo combo) => combo switch
    {
        ControllerTriggerCombo.APlusR3 => "A+R3",
        _ => "A+L3"
    };

    public void Reset()
    {
        _wasComboDown = false;
        _wasButtonBDown = false;
        _lastComboTimeMs = long.MinValue;
        _ignoreStickUntilMs = long.MinValue;
        _highlightedDirection = null;
    }

    public ControllerDialerAction ProcessSample(
        ushort buttons,
        short rightThumbX,
        short rightThumbY,
        bool isDialerVisible,
        long timestampMs,
        bool isAutoDismissPending = false)
    {
        ushort activeComboMask = TriggerCombo == ControllerTriggerCombo.APlusR3 ? ComboAR3Mask : ComboAL3Mask;
        bool comboDown = (buttons & activeComboMask) == activeComboMask;
        bool r3Down = (buttons & ButtonRightThumb) != 0;
        bool buttonBDown = (buttons & ButtonB) != 0;

        bool toggleOrBack = false;
        bool highlightChanged = false;
        RadialSliceDirection? selectedDirection = null;

        // Rising edge detection for active combo (A + L3 or A + R3)
        if (comboDown && !_wasComboDown)
        {
            if (_lastComboTimeMs == long.MinValue || timestampMs - _lastComboTimeMs >= _comboCooldownMs)
            {
                toggleOrBack = true;
                _lastComboTimeMs = timestampMs;
                _ignoreStickUntilMs = timestampMs + _stickLockoutMs;

                // Safe cancel: clear any active highlight so releasing the stick after combo won't fire a slice
                if (_highlightedDirection.HasValue)
                {
                    _highlightedDirection = null;
                    highlightChanged = true;
                }
            }
        }
        _wasComboDown = comboDown;

        // Rising edge detection for B button during auto-dismiss window
        bool instantDismiss = isDialerVisible && isAutoDismissPending && buttonBDown && !_wasButtonBDown;
        _wasButtonBDown = buttonBDown;

        if (toggleOrBack)
        {
            return new ControllerDialerAction(
                ToggleOrBack: true,
                HighlightChanged: highlightChanged,
                HighlightedDirection: _highlightedDirection,
                SelectedDirection: null,
                InstantDismiss: false);
        }

        if (instantDismiss)
        {
            if (_highlightedDirection.HasValue)
            {
                _highlightedDirection = null;
                highlightChanged = true;
            }
            _ignoreStickUntilMs = timestampMs + _stickLockoutMs;

            return new ControllerDialerAction(
                ToggleOrBack: false,
                HighlightChanged: highlightChanged,
                HighlightedDirection: null,
                SelectedDirection: null,
                InstantDismiss: true);
        }

        // If the dialer is not visible, clear any stale highlight state and ignore right stick
        if (!isDialerVisible)
        {
            if (_highlightedDirection.HasValue)
            {
                _highlightedDirection = null;
                highlightChanged = true;
            }

            return new ControllerDialerAction(false, highlightChanged, null, null);
        }

        // Ignore right-stick engagement while R3 is held (when using A+R3) or during post-combo/post-selection lockout
        bool blockForR3Deflection = TriggerCombo == ControllerTriggerCombo.APlusR3 && r3Down;
        if (blockForR3Deflection || (_ignoreStickUntilMs != long.MinValue && timestampMs < _ignoreStickUntilMs))
        {
            return ControllerDialerAction.None;
        }

        double nx = NormalizeAxis(rightThumbX);
        double ny = NormalizeAxis(rightThumbY);
        double magnitude = Math.Sqrt(nx * nx + ny * ny);

        if (magnitude >= _engageThreshold)
        {
            var dir = ComputeDirectionWithHysteresis(nx, ny, _highlightedDirection);
            if (_highlightedDirection != dir)
            {
                _highlightedDirection = dir;
                highlightChanged = true;
            }
        }
        else if (magnitude <= _releaseThreshold)
        {
            if (_highlightedDirection.HasValue)
            {
                selectedDirection = _highlightedDirection.Value;
                _highlightedDirection = null;
                highlightChanged = true;
                // Anti-snapback cooldown so spring recoil past center cannot accidentally engage the opposite slice
                _ignoreStickUntilMs = timestampMs + _stickLockoutMs;
            }
        }
        // In the hysteresis band (_releaseThreshold < magnitude < _engageThreshold),
        // keep _highlightedDirection locked to avoid noisy angle jitter near center.

        return new ControllerDialerAction(
            ToggleOrBack: false,
            HighlightChanged: highlightChanged,
            HighlightedDirection: _highlightedDirection,
            SelectedDirection: selectedDirection);
    }

    public static double NormalizeAxis(short rawValue)
    {
        if (rawValue == short.MinValue) return -1.0;
        return Math.Clamp(rawValue / 32767.0, -1.0, 1.0);
    }

    public static RadialSliceDirection ComputeDirection(double nx, double ny)
    {
        // Atan2(x, y) yields clockwise angle from North (Up = 0°, East = 90°, South = 180°, West = -90°/270°)
        double angleDeg = Math.Atan2(nx, ny) * (180.0 / Math.PI);
        if (angleDeg < 0) angleDeg += 360.0;

        int sector = (int)Math.Floor(((angleDeg + 22.5) % 360.0) / 45.0);
        return (RadialSliceDirection)sector;
    }

    public static RadialSliceDirection ComputeDirectionWithHysteresis(
        double nx,
        double ny,
        RadialSliceDirection? currentDirection,
        double hysteresisDeg = DefaultAngularHysteresisDeg)
    {
        if (!currentDirection.HasValue || hysteresisDeg <= 0.0)
        {
            return ComputeDirection(nx, ny);
        }

        double angleDeg = Math.Atan2(nx, ny) * (180.0 / Math.PI);
        if (angleDeg < 0) angleDeg += 360.0;

        double currentCenterDeg = (int)currentDirection.Value * 45.0;
        double delta = Math.Abs(angleDeg - currentCenterDeg);
        if (delta > 180.0) delta = 360.0 - delta;

        if (delta <= 22.5 + hysteresisDeg)
        {
            return currentDirection.Value;
        }

        int sector = (int)Math.Floor(((angleDeg + 22.5) % 360.0) / 45.0);
        return (RadialSliceDirection)sector;
    }
}
