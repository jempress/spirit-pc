using System.Runtime.InteropServices;

namespace Spirit;

/// <summary>
/// Thin wrapper over user32!SendInput. This is the same API real mouse drivers,
/// remote desktop clients, and accessibility tools use to inject input — it goes
/// through the normal HID input stack, so anything listening for mouse events
/// (games, the desktop, whatever) sees it as legitimate input.
/// </summary>
public static class InputSender
{
    // --- Win32 interop layout. Struct layout must match the OS ABI exactly. ---

    [StructLayout(LayoutKind.Sequential)]
    private struct MOUSEINPUT
    {
        public int dx;
        public int dy;
        public uint mouseData;
        public uint dwFlags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct INPUT
    {
        public uint type;       // INPUT_MOUSE = 0
        public MOUSEINPUT mi;
    }

    private const uint INPUT_MOUSE = 0;

    private const uint MOUSEEVENTF_MOVE = 0x0001;
    private const uint MOUSEEVENTF_LEFTDOWN = 0x0002;
    private const uint MOUSEEVENTF_LEFTUP = 0x0004;
    private const uint MOUSEEVENTF_RIGHTDOWN = 0x0008;
    private const uint MOUSEEVENTF_RIGHTUP = 0x0010;
    private const uint MOUSEEVENTF_WHEEL = 0x0800;
    private const uint MOUSEEVENTF_HWHEEL = 0x1000;

    private const uint WHEEL_DELTA = 120; // one notch, per Win32 convention

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

    [DllImport("user32.dll")]
    private static extern bool GetKeyboardState(byte[] lpKeyState);

    [DllImport("user32.dll")]
    private static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, IntPtr dwExtraInfo);

    private const byte VK_CONTROL = 0x11;
    private const uint KEYEVENTF_KEYUP = 0x0002;

    private static void Send(INPUT input)
    {
        var arr = new[] { input };
        uint sent = SendInput(1, arr, Marshal.SizeOf<INPUT>());
        if (sent == 0)
        {
            int err = Marshal.GetLastWin32Error();
            Console.WriteLine($"[InputSender] SendInput failed, GetLastError={err}");
        }
    }

    /// <summary>Relative cursor move — dx/dy in pixels, accumulated from phone-side deltas.</summary>
    public static void Move(int dx, int dy)
    {
        Send(new INPUT
        {
            type = INPUT_MOUSE,
            mi = new MOUSEINPUT { dx = dx, dy = dy, dwFlags = MOUSEEVENTF_MOVE }
        });
    }

    public static void ClickLeft()
    {
        Send(new INPUT { type = INPUT_MOUSE, mi = new MOUSEINPUT { dwFlags = MOUSEEVENTF_LEFTDOWN } });
        Send(new INPUT { type = INPUT_MOUSE, mi = new MOUSEINPUT { dwFlags = MOUSEEVENTF_LEFTUP } });
    }

    public static void ClickRight()
    {
        Send(new INPUT { type = INPUT_MOUSE, mi = new MOUSEINPUT { dwFlags = MOUSEEVENTF_RIGHTDOWN } });
        Send(new INPUT { type = INPUT_MOUSE, mi = new MOUSEINPUT { dwFlags = MOUSEEVENTF_RIGHTUP } });
    }

    public static void LeftDown() =>
        Send(new INPUT { type = INPUT_MOUSE, mi = new MOUSEINPUT { dwFlags = MOUSEEVENTF_LEFTDOWN } });

    public static void LeftUp() =>
        Send(new INPUT { type = INPUT_MOUSE, mi = new MOUSEINPUT { dwFlags = MOUSEEVENTF_LEFTUP } });

    public static void Scroll(int notches)
    {
        Send(new INPUT
        {
            type = INPUT_MOUSE,
            mi = new MOUSEINPUT { dwFlags = MOUSEEVENTF_WHEEL, mouseData = unchecked((uint)(notches * (int)WHEEL_DELTA)) }
        });
    }

    public static void HScroll(int notches)
    {
        Send(new INPUT
        {
            type = INPUT_MOUSE,
            mi = new MOUSEINPUT { dwFlags = MOUSEEVENTF_HWHEEL, mouseData = unchecked((uint)(notches * (int)WHEEL_DELTA)) }
        });
    }

    /// <summary>
    /// Windows has no native pinch-zoom input event for arbitrary apps — the universal
    /// convention apps actually listen for is Ctrl+MouseWheel (Chrome, VS Code, Photos,
    /// most image/PDF viewers all bind to it). So we hold Ctrl, scroll, release Ctrl.
    /// </summary>
    public static void Zoom(int notches)
    {
        keybd_event(VK_CONTROL, 0, 0, IntPtr.Zero);
        Scroll(notches);
        keybd_event(VK_CONTROL, 0, KEYEVENTF_KEYUP, IntPtr.Zero);
    }
}
