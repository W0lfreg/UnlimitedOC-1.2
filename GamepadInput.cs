using System;
using System.Runtime.InteropServices;

namespace UnlimitedOC
{
    [Flags]
    public enum GamepadButtons : ushort
    {
        None        = 0x0000,
        DPadUp      = 0x0001,
        DPadDown    = 0x0002,
        DPadLeft    = 0x0004,
        DPadRight   = 0x0008,
        Start       = 0x0010,
        Back        = 0x0020,
        LeftThumb   = 0x0040,
        RightThumb  = 0x0080,
        LeftShoulder  = 0x0100,
        RightShoulder = 0x0200,
        A           = 0x1000,
        B           = 0x2000,
        X           = 0x4000,
        Y           = 0x8000
    }

    public struct GamepadState
    {
        public bool IsConnected;
        public GamepadButtons Buttons;
        public short LeftTrigger;
        public short RightTrigger;
        public short ThumbLX;
        public short ThumbLY;
        public short ThumbRX;
        public short ThumbRY;
    }

    internal static class GamepadInput
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct XINPUT_STATE
        {
            public uint dwPacketNumber;
            public XINPUT_GAMEPAD Gamepad;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct XINPUT_GAMEPAD
        {
            public ushort wButtons;
            public byte bLeftTrigger;
            public byte bRightTrigger;
            public short sThumbLX;
            public short sThumbLY;
            public short sThumbRX;
            public short sThumbRY;
        }

        [DllImport("xinput1_4.dll", EntryPoint = "XInputGetState")]
        private static extern int XInputGetState_1_4(int dwUserIndex, out XINPUT_STATE pState);

        [DllImport("xinput1_3.dll", EntryPoint = "XInputGetState")]
        private static extern int XInputGetState_1_3(int dwUserIndex, out XINPUT_STATE pState);

        public static GamepadState GetState(int index)
        {
            var state = new GamepadState
            {
                IsConnected = false,
                Buttons = GamepadButtons.None
            };

            XINPUT_STATE nativeState;

            int result = -1;
            try
            {
                result = XInputGetState_1_4(index, out nativeState);
            }
            catch
            {
                try
                {
                    result = XInputGetState_1_3(index, out nativeState);
                }
                catch
                {
                    return state;
                }
            }

            if (result != 0)
                return state;

            state.IsConnected = true;
            state.Buttons = (GamepadButtons)nativeState.Gamepad.wButtons;
            state.LeftTrigger = nativeState.Gamepad.bLeftTrigger;
            state.RightTrigger = nativeState.Gamepad.bRightTrigger;
            state.ThumbLX = nativeState.Gamepad.sThumbLX;
            state.ThumbLY = nativeState.Gamepad.sThumbLY;
            state.ThumbRX = nativeState.Gamepad.sThumbRX;
            state.ThumbRY = nativeState.Gamepad.sThumbRY;

            return state;
        }
    }
}
