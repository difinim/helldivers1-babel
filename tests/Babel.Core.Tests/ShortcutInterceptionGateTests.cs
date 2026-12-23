using Babel.Core.Services;
using Xunit;

namespace Babel.Core.Tests;

public class ShortcutInterceptionGateTests
{
    [Theory]
    [InlineData(false, false, false, false, false)]
    [InlineData(true, false, false, false, false)]
    [InlineData(false, true, false, false, false)]
    [InlineData(true, true, false, false, true)]
    [InlineData(false, false, true, false, true)]
    [InlineData(true, false, true, false, true)]
    [InlineData(false, true, true, false, true)]
    [InlineData(true, true, true, false, true)]
    [InlineData(true, true, false, true, false)]
    [InlineData(false, false, true, true, false)]
    [InlineData(true, true, true, true, false)]
    public void ShouldIntercept_FollowsExpectedTruthTable(
        bool isPipeConnected,
        bool isGameFocused,
        bool isDialerPreviewOpen,
        bool isShortcutRecorderActive,
        bool expected)
    {
        bool actual = ShortcutInterceptionGate.ShouldIntercept(
            isPipeConnected,
            isGameFocused,
            isDialerPreviewOpen,
            isShortcutRecorderActive);

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void IsForegroundProcessGame_MatchesKnownTargetPidWithoutCallingFallback()
    {
        bool fallbackCalled = false;

        bool match = ShortcutInterceptionGate.IsForegroundProcessGame(
            foregroundProcessId: 4242,
            targetGameProcessId: 4242,
            fallbackProcessNameCheck: _ =>
            {
                fallbackCalled = true;
                return false;
            });

        Assert.True(match);
        Assert.False(fallbackCalled);
    }

    [Fact]
    public void IsForegroundProcessGame_RejectsNonMatchingPidWithoutCallingFallback()
    {
        bool fallbackCalled = false;

        bool match = ShortcutInterceptionGate.IsForegroundProcessGame(
            foregroundProcessId: 9999,
            targetGameProcessId: 4242,
            fallbackProcessNameCheck: _ =>
            {
                fallbackCalled = true;
                return true;
            });

        Assert.False(match);
        Assert.False(fallbackCalled);
    }

    [Fact]
    public void IsForegroundProcessGame_ZeroForegroundPid_ReturnsFalseWithoutFallback()
    {
        bool fallbackCalled = false;

        bool match = ShortcutInterceptionGate.IsForegroundProcessGame(
            foregroundProcessId: 0,
            targetGameProcessId: null,
            fallbackProcessNameCheck: _ =>
            {
                fallbackCalled = true;
                return true;
            });

        Assert.False(match);
        Assert.False(fallbackCalled);
    }

    [Fact]
    public void IsForegroundProcessGame_NullTargetPid_UsesFallback()
    {
        uint checkedPid = 0;

        bool match = ShortcutInterceptionGate.IsForegroundProcessGame(
            foregroundProcessId: 1337,
            targetGameProcessId: null,
            fallbackProcessNameCheck: pid =>
            {
                checkedPid = pid;
                return pid == 1337;
            });

        Assert.True(match);
        Assert.Equal(1337u, checkedPid);
    }
}
