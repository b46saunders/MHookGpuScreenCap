using System.ComponentModel;
using System.Runtime.InteropServices;

namespace ScreenCapHelper.DesktopTests.Infrastructure;

internal static class NativeInput
{
    internal const ushort Escape = 0x1B;
    internal const ushort Tab = 0x09;
    internal const ushort Alt = 0x12;
    internal const ushort LetterA = 0x41;
    internal const ushort LetterP = 0x50;
    internal const ushort Control = 0x11;

    internal static void KeyPress(ushort key)
    {
        Send(Keyboard(key, false), Keyboard(key, true));
    }

    internal static void KeyChord(ushort modifier, ushort key)
    {
        Send(Keyboard(modifier, false), Keyboard(key, false), Keyboard(key, true), Keyboard(modifier, true));
    }

    internal static void KeyChord(ushort firstModifier, ushort secondModifier, ushort key)
    {
        Send(
            Keyboard(firstModifier, false), Keyboard(secondModifier, false), Keyboard(key, false),
            Keyboard(key, true), Keyboard(secondModifier, true), Keyboard(firstModifier, true));
    }

    internal static void MouseClick(MouseButton button)
    {
        (uint down, uint up, uint data) = button switch
        {
            MouseButton.Left => (0x0002u, 0x0004u, 0u),
            MouseButton.Right => (0x0008u, 0x0010u, 0u),
            MouseButton.Middle => (0x0020u, 0x0040u, 0u),
            MouseButton.X => (0x0080u, 0x0100u, 1u),
            _ => throw new ArgumentOutOfRangeException(nameof(button)),
        };
        Send(Mouse(down, data), Mouse(up, data));
    }

    internal static void Drag(NativePoint start, NativePoint end)
    {
        NativeWindows.SetCursorPosition(start.X, start.Y);
        Send(Mouse(0x0002, 0));
        for (int step = 1; step <= 10; step++)
        {
            int x = start.X + ((end.X - start.X) * step / 10);
            int y = start.Y + ((end.Y - start.Y) * step / 10);
            NativeWindows.SetCursorPosition(x, y);
            if (step < 10)
            {
                Thread.Sleep(20);
            }
        }

        Send(Mouse(0x0004, 0));
    }

    internal static void MouseDown(MouseButton button)
    {
        uint flag = button == MouseButton.Left ? 0x0002u : throw new ArgumentOutOfRangeException(nameof(button));
        Send(Mouse(flag, 0));
    }

    internal static void MouseUp(MouseButton button)
    {
        uint flag = button == MouseButton.Left ? 0x0004u : throw new ArgumentOutOfRangeException(nameof(button));
        Send(Mouse(flag, 0));
    }

    private static Input Keyboard(ushort key, bool up) => new()
    {
        Type = 1,
        Data = new InputUnion { Keyboard = new KeyboardInput { VirtualKey = key, Flags = up ? 0x0002u : 0 } },
    };

    private static Input Mouse(uint flags, uint data) => new()
    {
        Type = 0,
        Data = new InputUnion { Mouse = new MouseInput { Flags = flags, MouseData = data } },
    };

    private static void Send(params Input[] inputs)
    {
        uint sent = SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<Input>());
        if (sent != inputs.Length)
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), $"SendInput sent {sent} of {inputs.Length} events.");
        }
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint count, Input[] inputs, int size);

    [StructLayout(LayoutKind.Sequential)]
    private struct Input
    {
        internal uint Type;
        internal InputUnion Data;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct InputUnion
    {
        [FieldOffset(0)] internal MouseInput Mouse;
        [FieldOffset(0)] internal KeyboardInput Keyboard;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MouseInput
    {
        internal int X;
        internal int Y;
        internal uint MouseData;
        internal uint Flags;
        internal uint Time;
        internal UIntPtr ExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KeyboardInput
    {
        internal ushort VirtualKey;
        internal ushort ScanCode;
        internal uint Flags;
        internal uint Time;
        internal UIntPtr ExtraInfo;
    }
}

internal enum MouseButton
{
    Left,
    Right,
    Middle,
    X,
}
