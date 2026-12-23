using Babel.Core.Models;
using Babel.Core.Services;
using Xunit;

namespace Babel.Core.Tests;

public class RadialDialerMouseLogicTests
{
    [Fact]
    public void FirstMove_SetsAnchorWithoutHighlighting()
    {
        var logic = new RadialDialerMouseLogic();

        var first = logic.ProcessMove(500, 400);

        Assert.False(first.HighlightChanged);
        Assert.Null(first.HighlightedDirection);
        Assert.Null(logic.CurrentHighlightedDirection);
    }

    [Fact]
    public void SmallMovementWithinDeadzone_DoesNotHighlight()
    {
        var logic = new RadialDialerMouseLogic(deadzoneRadiusPx: 24.0, maxLeashRadiusPx: 64.0);
        logic.ProcessMove(500, 500);

        var jitter = logic.ProcessMove(510, 490); // distance ~14.1 < 24

        Assert.False(jitter.HighlightChanged);
        Assert.Null(jitter.HighlightedDirection);
        Assert.Null(logic.CurrentHighlightedDirection);
    }

    [Theory]
    [InlineData(0, -40, RadialSliceDirection.North)]
    [InlineData(35, -35, RadialSliceDirection.NorthEast)]
    [InlineData(40, 0, RadialSliceDirection.East)]
    [InlineData(35, 35, RadialSliceDirection.SouthEast)]
    [InlineData(0, 40, RadialSliceDirection.South)]
    [InlineData(-35, 35, RadialSliceDirection.SouthWest)]
    [InlineData(-40, 0, RadialSliceDirection.West)]
    [InlineData(-35, -35, RadialSliceDirection.NorthWest)]
    public void RelativeMovement_MapsAllEightDirectionsInScreenCoordinates(double dx, double dy, RadialSliceDirection expected)
    {
        var logic = new RadialDialerMouseLogic();
        logic.SetAnchor(500, 500);

        var result = logic.ProcessMove(500 + dx, 500 + dy);

        Assert.True(result.HighlightChanged);
        Assert.Equal(expected, result.HighlightedDirection);
        Assert.Equal(expected, logic.CurrentHighlightedDirection);
    }

    [Fact]
    public void FloatingLeash_AllowsQuickDirectionReversalAfterLongDrag()
    {
        var logic = new RadialDialerMouseLogic(deadzoneRadiusPx: 24.0, maxLeashRadiusPx: 64.0);
        logic.SetAnchor(500, 500);

        // Drag far East (300px right) -> anchor is pulled to (736, 500)
        var east = logic.ProcessMove(800, 500);
        Assert.True(east.HighlightChanged);
        Assert.Equal(RadialSliceDirection.East, east.HighlightedDirection);

        // Move back West by 100px to x=700 (which is 36px West of pulled anchor 736, well past 24px deadzone)
        var west = logic.ProcessMove(700, 500);
        Assert.True(west.HighlightChanged);
        Assert.Equal(RadialSliceDirection.West, west.HighlightedDirection);
    }

    [Fact]
    public void Reset_ClearsAnchorAndHighlight()
    {
        var logic = new RadialDialerMouseLogic();
        logic.SetAnchor(500, 500);

        var east = logic.ProcessMove(540, 500);
        Assert.Equal(RadialSliceDirection.East, east.HighlightedDirection);

        logic.Reset();
        Assert.Null(logic.CurrentHighlightedDirection);

        // Next move establishes a new anchor without immediately highlighting
        var reanchor = logic.ProcessMove(900, 900);
        Assert.False(reanchor.HighlightChanged);
        Assert.Null(logic.CurrentHighlightedDirection);

        // Moving North from new anchor highlights North
        var north = logic.ProcessMove(900, 860);
        Assert.True(north.HighlightChanged);
        Assert.Equal(RadialSliceDirection.North, north.HighlightedDirection);
    }

    [Fact]
    public void AngularHysteresis_RetainsCurrentSliceNearBorderAndSnapsPastMargin()
    {
        var logic = new RadialDialerMouseLogic(deadzoneRadiusPx: 24.0, maxLeashRadiusPx: 64.0);
        logic.SetAnchor(500, 500);

        // Highlight North (0 deg, radius 40)
        var north = logic.ProcessMove(500, 460);
        Assert.True(north.HighlightChanged);
        Assert.Equal(RadialSliceDirection.North, north.HighlightedDirection);

        // Move to 25 deg clockwise from North (past 22.5 deg border, within 27.5 deg hysteresis band)
        double rad25 = 25.0 * System.Math.PI / 180.0;
        var sticky = logic.ProcessMove(500 + 40 * System.Math.Sin(rad25), 500 - 40 * System.Math.Cos(rad25));
        Assert.False(sticky.HighlightChanged);
        Assert.Equal(RadialSliceDirection.North, logic.CurrentHighlightedDirection);

        // Move to 30 deg clockwise from North (past 27.5 deg hysteresis margin) -> snaps to NorthEast
        double rad30 = 30.0 * System.Math.PI / 180.0;
        var snapped = logic.ProcessMove(500 + 40 * System.Math.Sin(rad30), 500 - 40 * System.Math.Cos(rad30));
        Assert.True(snapped.HighlightChanged);
        Assert.Equal(RadialSliceDirection.NorthEast, snapped.HighlightedDirection);
    }
}
