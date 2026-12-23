using System;
using System.Runtime.InteropServices;

namespace Babel.App.Services;

internal static class XInputNative
{
    public const uint ErrorSuccess = 0;
    public const uint ErrorDeviceNotConnected = 1167;
    public const int MaxUserCount = 4;

    [StructLayout(LayoutKind.Sequential)]
    public struct XINPUT_GAMEPAD
    {
        public ushort wButtons;
        public byte bLeftTrigger;
        public byte bRightTrigger;
        public short sThumbLX;
        public short sThumbLY;
        public short sThumbRX;
        public short sThumbRY;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct XINPUT_STATE
    {
        public uint dwPacketNumber;
        public XINPUT_GAMEPAD Gamepad;
    }

    private enum XInputLibrary
    {
        Unknown,
        XInput14,
        XInput910,
        Unavailable
    }

    private static XInputLibrary _library = XInputLibrary.Unknown;

    [DllImport("xinput1_4.dll", EntryPoint = "XInputGetState")]
    private static extern uint XInputGetState14(uint dwUserIndex, out XINPUT_STATE pState);

    [DllImport("xinput9_1_0.dll", EntryPoint = "XInputGetState")]
    private static extern uint XInputGetState910(uint dwUserIndex, out XINPUT_STATE pState);

    public static bool TryGetState(uint dwUserIndex, out XINPUT_STATE state)
    {
        state = default;

        if (_library == XInputLibrary.Unavailable)
        {
            return false;
        }

        if (_library == XInputLibrary.Unknown || _library == XInputLibrary.XInput14)
        {
            try
            {
                uint res = XInputGetState14(dwUserIndex, out state);
                _library = XInputLibrary.XInput14;
                return res == ErrorSuccess;
            }
            catch (DllNotFoundException)
            {
                _library = XInputLibrary.XInput910;
            }
            catch (EntryPointNotFoundException)
            {
                _library = XInputLibrary.XInput910;
            }
        }

        if (_library == XInputLibrary.XInput910)
        {
            try
            {
                uint res = XInputGetState910(dwUserIndex, out state);
                return res == ErrorSuccess;
            }
            catch (DllNotFoundException)
            {
                _library = XInputLibrary.Unavailable;
                return false;
            }
            catch (EntryPointNotFoundException)
            {
                _library = XInputLibrary.Unavailable;
                return false;
            }
        }

        return false;
    }
}
