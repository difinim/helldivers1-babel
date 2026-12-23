using System;
using Babel.Core.Models;

namespace Babel.Core.Services;

public readonly record struct MouseDialerMoveResult(
    bool HighlightChanged,
    RadialSliceDirection? HighlightedDirection)
{
    public static readonly MouseDialerMoveResult None = new(false, null);
}

/// <summary>
/// Pure, deterministic state machine that translates relative mouse cursor movements
/// into 8-way Radial Dialer slice highlight updates using an anchor point, deadzone,
/// and floating leash so direction changes stay snappy regardless of overlay position.
/// </summary>
public class RadialDialerMouseLogic
{
    public const double DefaultDeadzoneRadiusPx = 24.0;
    public const double DefaultMaxLeashRadiusPx = 64.0;

    private readonly double _deadzoneRadiusPx;
    private readonly double _maxLeashRadiusPx;

    private bool _hasAnchor;
    private double _anchorX;
    private double _anchorY;
    private RadialSliceDirection? _highlightedDirection;

    public RadialSliceDirection? CurrentHighlightedDirection => _highlightedDirection;

    public RadialDialerMouseLogic(
        double deadzoneRadiusPx = DefaultDeadzoneRadiusPx,
        double maxLeashRadiusPx = DefaultMaxLeashRadiusPx)
    {
        if (deadzoneRadiusPx < 1.0) deadzoneRadiusPx = 1.0;
        if (maxLeashRadiusPx < deadzoneRadiusPx) maxLeashRadiusPx = deadzoneRadiusPx;

        _deadzoneRadiusPx = deadzoneRadiusPx;
        _maxLeashRadiusPx = maxLeashRadiusPx;
    }

    public void Reset()
    {
        _hasAnchor = false;
        _anchorX = 0;
        _anchorY = 0;
        _highlightedDirection = null;
    }

    public void SetAnchor(double x, double y)
    {
        _anchorX = x;
        _anchorY = y;
        _hasAnchor = true;
    }

    /// <summary>
    /// Processes a screen-space cursor position (where +X is right and +Y is down).
    /// </summary>
    public MouseDialerMoveResult ProcessMove(double screenX, double screenY)
    {
        if (!_hasAnchor)
        {
            _anchorX = screenX;
            _anchorY = screenY;
            _hasAnchor = true;
            return MouseDialerMoveResult.None;
        }

        double dx = screenX - _anchorX;
        double dy = screenY - _anchorY;
        double distance = Math.Sqrt(dx * dx + dy * dy);

        if (distance < _deadzoneRadiusPx)
        {
            return MouseDialerMoveResult.None;
        }

        // Pull anchor along the movement vector if cursor exceeds the floating leash radius
        if (distance > _maxLeashRadiusPx)
        {
            double scale = _maxLeashRadiusPx / distance;
            _anchorX = screenX - dx * scale;
            _anchorY = screenY - dy * scale;
        }

        // Windows screen Y increases downward; negate dy so North is upward (0, +1)
        var dir = RadialDialerControllerLogic.ComputeDirectionWithHysteresis(dx, -dy, _highlightedDirection);
        if (_highlightedDirection != dir)
        {
            _highlightedDirection = dir;
            return new MouseDialerMoveResult(true, dir);
        }

        return MouseDialerMoveResult.None;
    }
}
