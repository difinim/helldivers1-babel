using Babel.Core.Models;
using Babel.Core.Services;
using Xunit;

namespace Babel.Core.Tests;

public class RadialDialerControllerLogicTests
{
    private const ushort A = RadialDialerControllerLogic.ButtonA;
    private const ushort B = RadialDialerControllerLogic.ButtonB;
    private const ushort L3 = RadialDialerControllerLogic.ButtonLeftThumb;
    private const ushort R3 = RadialDialerControllerLogic.ButtonRightThumb;
    private const ushort ComboAL3 = RadialDialerControllerLogic.ComboAL3Mask;
    private const ushort ComboAR3 = RadialDialerControllerLogic.ComboAR3Mask;

    [Theory]
    [InlineData(0, 32767, RadialSliceDirection.North)]
    [InlineData(25000, 25000, RadialSliceDirection.NorthEast)]
    [InlineData(32767, 0, RadialSliceDirection.East)]
    [InlineData(25000, -25000, RadialSliceDirection.SouthEast)]
    [InlineData(0, -32768, RadialSliceDirection.South)]
    [InlineData(-25000, -25000, RadialSliceDirection.SouthWest)]
    [InlineData(-32768, 0, RadialSliceDirection.West)]
    [InlineData(-25000, 25000, RadialSliceDirection.NorthWest)]
    public void RightStick_MapsAllEightDirectionsAccurately(short rx, short ry, RadialSliceDirection expected)
    {
        var logic = new RadialDialerControllerLogic();

        var action = logic.ProcessSample(0, rx, ry, isDialerVisible: true, timestampMs: 1000);

        Assert.False(action.ToggleOrBack);
        Assert.True(action.HighlightChanged);
        Assert.Equal(expected, action.HighlightedDirection);
        Assert.Null(action.SelectedDirection);
    }

    [Fact]
    public void DefaultCombo_AL3_TriggersOnceOnRisingEdge_AndIgnoresAR3()
    {
        var logic = new RadialDialerControllerLogic();
        Assert.Equal(ControllerTriggerCombo.APlusL3, logic.TriggerCombo);

        // A + R3 should NOT trigger when default A + L3 is active
        Assert.False(logic.ProcessSample(ComboAR3, 0, 0, false, 80).ToggleOrBack);

        // Only A pressed -> no trigger
        Assert.False(logic.ProcessSample(A, 0, 0, false, 100).ToggleOrBack);

        // A + L3 pressed -> triggers once
        var trigger1 = logic.ProcessSample(ComboAL3, 0, 0, false, 120);
        Assert.True(trigger1.ToggleOrBack);

        // Still held -> does not repeat
        Assert.False(logic.ProcessSample(ComboAL3, 0, 0, true, 140).ToggleOrBack);
        Assert.False(logic.ProcessSample(ComboAL3, 0, 0, true, 500).ToggleOrBack);

        // Release L3 while keeping A held -> no trigger
        Assert.False(logic.ProcessSample(A, 0, 0, true, 520).ToggleOrBack);

        // Press L3 again while A held -> triggers back/close
        var trigger2 = logic.ProcessSample(ComboAL3, 0, 0, true, 540);
        Assert.True(trigger2.ToggleOrBack);
    }

    [Fact]
    public void OptionalCombo_AR3_TriggersOnAR3_AndIgnoresAL3()
    {
        var logic = new RadialDialerControllerLogic(ControllerTriggerCombo.APlusR3);

        // A + L3 should NOT trigger when A + R3 is configured
        Assert.False(logic.ProcessSample(ComboAL3, 0, 0, false, 100).ToggleOrBack);

        // A + R3 triggers once
        var trigger = logic.ProcessSample(ComboAR3, 0, 0, false, 120);
        Assert.True(trigger.ToggleOrBack);

        // Still held -> does not repeat
        Assert.False(logic.ProcessSample(ComboAR3, 0, 0, true, 300).ToggleOrBack);
    }

    [Fact]
    public void RightStick_HysteresisLocksDirectionUntilReleaseThreshold()
    {
        var logic = new RadialDialerControllerLogic();

        // Engage North (magnitude ~0.91 >= 0.60)
        var engage = logic.ProcessSample(0, 0, 30000, isDialerVisible: true, timestampMs: 1000);
        Assert.True(engage.HighlightChanged);
        Assert.Equal(RadialSliceDirection.North, engage.HighlightedDirection);
        Assert.Null(engage.SelectedDirection);

        // Drift into hysteresis band (magnitude ~0.40, angle shifted toward East):
        // should keep North locked and NOT fire selection yet
        var midBand = logic.ProcessSample(0, 12000, 5000, isDialerVisible: true, timestampMs: 1016);
        Assert.False(midBand.HighlightChanged);
        Assert.Equal(RadialSliceDirection.North, midBand.HighlightedDirection);
        Assert.Null(midBand.SelectedDirection);

        // Release below 0.25 -> selects locked North direction and clears highlight
        var release = logic.ProcessSample(0, 2000, 1000, isDialerVisible: true, timestampMs: 1032);
        Assert.True(release.HighlightChanged);
        Assert.Null(release.HighlightedDirection);
        Assert.Equal(RadialSliceDirection.North, release.SelectedDirection);
    }

    [Fact]
    public void RightStick_SnapBackWithinCooldownIsIgnored()
    {
        var logic = new RadialDialerControllerLogic();

        // Highlight North, then release at t=1000 -> selects North
        logic.ProcessSample(0, 0, 30000, isDialerVisible: true, timestampMs: 900);
        var select = logic.ProcessSample(0, 0, 0, isDialerVisible: true, timestampMs: 1000);
        Assert.Equal(RadialSliceDirection.North, select.SelectedDirection);

        // Spring snap-back hits South hard at t=1050 (within 150ms lockout) -> ignored
        var snapBack = logic.ProcessSample(0, 0, -28000, isDialerVisible: true, timestampMs: 1050);
        Assert.False(snapBack.HighlightChanged);
        Assert.Null(snapBack.HighlightedDirection);
        Assert.Null(snapBack.SelectedDirection);

        // After lockout expires (t=1160), deliberate tilt South works normally
        var deliberate = logic.ProcessSample(0, 0, -28000, isDialerVisible: true, timestampMs: 1160);
        Assert.True(deliberate.HighlightChanged);
        Assert.Equal(RadialSliceDirection.South, deliberate.HighlightedDirection);
    }

    [Fact]
    public void RightStick_IgnoredWhileR3HeldInAR3Mode_AndDuringPostComboLockout()
    {
        var logic = new RadialDialerControllerLogic(ControllerTriggerCombo.APlusR3);

        // Open dialer with A+R3 at t=1000 (slight stick deflection while clicking R3)
        var open = logic.ProcessSample(ComboAR3, 25000, 0, isDialerVisible: false, timestampMs: 1000);
        Assert.True(open.ToggleOrBack);

        // R3 still held at t=1020 with stick tilted -> ignored
        var whileHeld = logic.ProcessSample(R3, 25000, 0, isDialerVisible: true, timestampMs: 1020);
        Assert.False(whileHeld.HighlightChanged);
        Assert.Null(whileHeld.HighlightedDirection);

        // Released R3 at t=1080 (still within 150ms lockout) -> ignored
        var withinLockout = logic.ProcessSample(0, 25000, 0, isDialerVisible: true, timestampMs: 1080);
        Assert.False(withinLockout.HighlightChanged);
        Assert.Null(withinLockout.HighlightedDirection);

        // After lockout at t=1160 -> highlights East
        var afterLockout = logic.ProcessSample(0, 25000, 0, isDialerVisible: true, timestampMs: 1160);
        Assert.True(afterLockout.HighlightChanged);
        Assert.Equal(RadialSliceDirection.East, afterLockout.HighlightedDirection);
    }

    [Fact]
    public void Combo_AL3_WhileHighlighted_ClearsHighlightAndPreventsReleaseSelection()
    {
        var logic = new RadialDialerControllerLogic();

        // Highlight East
        var hl = logic.ProcessSample(0, 30000, 0, isDialerVisible: true, timestampMs: 1000);
        Assert.Equal(RadialSliceDirection.East, hl.HighlightedDirection);

        // Press A+L3 to cancel/back while still holding stick East
        var cancel = logic.ProcessSample(ComboAL3, 30000, 0, isDialerVisible: true, timestampMs: 1100);
        Assert.True(cancel.ToggleOrBack);
        Assert.True(cancel.HighlightChanged);
        Assert.Null(cancel.HighlightedDirection);
        Assert.Null(cancel.SelectedDirection);

        // Release buttons and stick -> must NOT fire East
        var release = logic.ProcessSample(0, 0, 0, isDialerVisible: true, timestampMs: 1300);
        Assert.Null(release.SelectedDirection);
    }

    [Fact]
    public void ExternalDismiss_ClearsStaleHighlight()
    {
        var logic = new RadialDialerControllerLogic();

        logic.ProcessSample(0, 0, 30000, isDialerVisible: true, timestampMs: 1000);
        Assert.Equal(RadialSliceDirection.North, logic.CurrentHighlightedDirection);

        // Dialer dismissed externally (e.g., idle timeout or keyboard)
        var afterDismiss = logic.ProcessSample(0, 0, 0, isDialerVisible: false, timestampMs: 1100);
        Assert.True(afterDismiss.HighlightChanged);
        Assert.Null(afterDismiss.HighlightedDirection);
        Assert.Null(afterDismiss.SelectedDirection);
        Assert.Null(logic.CurrentHighlightedDirection);
    }

    [Fact]
    public void Config_Defaults_HaveControllerEnabledAndAPlusL3Combo()
    {
        var config = new BabelConfig();
        Assert.True(config.RadialDialerControllerEnabled);
        Assert.Equal(ControllerTriggerCombo.APlusL3, config.RadialDialerControllerCombo);
        Assert.Equal("A+L3", RadialDialerControllerLogic.GetComboLabel(ControllerTriggerCombo.APlusL3));
        Assert.Equal("A+R3", RadialDialerControllerLogic.GetComboLabel(ControllerTriggerCombo.APlusR3));
    }

    [Fact]
    public void ButtonB_DuringAutoDismissWindow_TriggersInstantDismissOnceOnRisingEdge()
    {
        var logic = new RadialDialerControllerLogic();

        // Press B during auto-dismiss window -> triggers instant dismiss
        var dismiss = logic.ProcessSample(B, 0, 0, isDialerVisible: true, timestampMs: 1000, isAutoDismissPending: true);
        Assert.True(dismiss.InstantDismiss);
        Assert.False(dismiss.ToggleOrBack);
        Assert.Null(dismiss.SelectedDirection);

        // Still held -> does not repeat
        var held = logic.ProcessSample(B, 0, 0, isDialerVisible: true, timestampMs: 1016, isAutoDismissPending: true);
        Assert.False(held.InstantDismiss);
    }

    [Fact]
    public void ButtonB_OutsideAutoDismissWindow_OrWhenHidden_IsIgnored()
    {
        var logic = new RadialDialerControllerLogic();

        // Visible, but NOT in auto-dismiss window -> ignored
        var notAutoDismiss = logic.ProcessSample(B, 0, 0, isDialerVisible: true, timestampMs: 1000, isAutoDismissPending: false);
        Assert.False(notAutoDismiss.InstantDismiss);

        // Release B
        logic.ProcessSample(0, 0, 0, isDialerVisible: true, timestampMs: 1050, isAutoDismissPending: false);

        // Hidden, even if flag true -> ignored
        var hidden = logic.ProcessSample(B, 0, 0, isDialerVisible: false, timestampMs: 1100, isAutoDismissPending: true);
        Assert.False(hidden.InstantDismiss);
    }

    [Fact]
    public void ButtonB_HeldBeforeAutoDismissWindow_DoesNotTriggerUntilReleasedAndRepressed()
    {
        var logic = new RadialDialerControllerLogic();

        // B already held before entering auto-dismiss window
        Assert.False(logic.ProcessSample(B, 0, 0, isDialerVisible: true, timestampMs: 1000, isAutoDismissPending: false).InstantDismiss);

        // Enters auto-dismiss window while B is still held -> must NOT trigger
        Assert.False(logic.ProcessSample(B, 0, 0, isDialerVisible: true, timestampMs: 1016, isAutoDismissPending: true).InstantDismiss);

        // Release B
        Assert.False(logic.ProcessSample(0, 0, 0, isDialerVisible: true, timestampMs: 1032, isAutoDismissPending: true).InstantDismiss);

        // Fresh press of B -> triggers instant dismiss
        Assert.True(logic.ProcessSample(B, 0, 0, isDialerVisible: true, timestampMs: 1048, isAutoDismissPending: true).InstantDismiss);
    }

    [Fact]
    public void RightStick_AngularHysteresisPreventsBoundaryFlickerAndSnapsPastMargin()
    {
        var logic = new RadialDialerControllerLogic();

        // Engage North (0 degrees)
        var north = logic.ProcessSample(0, 0, 30000, isDialerVisible: true, timestampMs: 1000);
        Assert.Equal(RadialSliceDirection.North, north.HighlightedDirection);

        // Move to 25 degrees clockwise (just past 22.5 deg border, but inside 27.5 deg hysteresis band)
        short rx25 = (short)(30000 * System.Math.Sin(25.0 * System.Math.PI / 180.0));
        short ry25 = (short)(30000 * System.Math.Cos(25.0 * System.Math.PI / 180.0));
        var sticky = logic.ProcessSample(0, rx25, ry25, isDialerVisible: true, timestampMs: 1016);
        Assert.False(sticky.HighlightChanged);
        Assert.Equal(RadialSliceDirection.North, sticky.HighlightedDirection);

        // Move to 30 degrees clockwise (past 27.5 deg margin) -> snaps cleanly to NorthEast
        short rx30 = (short)(30000 * System.Math.Sin(30.0 * System.Math.PI / 180.0));
        short ry30 = (short)(30000 * System.Math.Cos(30.0 * System.Math.PI / 180.0));
        var snapped = logic.ProcessSample(0, rx30, ry30, isDialerVisible: true, timestampMs: 1032);
        Assert.True(snapped.HighlightChanged);
        Assert.Equal(RadialSliceDirection.NorthEast, snapped.HighlightedDirection);
    }
}
