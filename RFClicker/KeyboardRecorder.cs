using System;
using System.ComponentModel;
using System.Runtime.InteropServices;

namespace RFTool.RFClicker;

/// <summary>
/// Hook keyboard global, hanya terpasang selama perekaman macro.
/// Pengganti RFClicker.Hook.dll milik program asli.
/// </summary>
public sealed class KeyboardRecorder : IDisposable
{
    private const int WH_KEYBOARD_LL = 13;
    private const int WM_KEYDOWN = 0x0100;
    private const int WM_SYSKEYDOWN = 0x0104;

    private delegate IntPtr HookProc(int code, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int id, HookProc proc, IntPtr module, uint threadId);

    [DllImport("user32.dll")]
    private static extern bool UnhookWindowsHookEx(IntPtr hook);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandle(string? name);

    private readonly HookProc proc;
    private IntPtr hook;

    public KeyboardRecorder() => proc = OnKeyboard;

    public event Action<int>? KeyPressed;

    public void Start()
    {
        if (hook != IntPtr.Zero)
            return;

        hook = SetWindowsHookEx(WH_KEYBOARD_LL, proc, GetModuleHandle(null), 0);

        if (hook == IntPtr.Zero)
            throw new Win32Exception(Marshal.GetLastWin32Error());
    }

    public void Stop()
    {
        if (hook == IntPtr.Zero)
            return;

        UnhookWindowsHookEx(hook);
        hook = IntPtr.Zero;
    }

    private IntPtr OnKeyboard(int code, IntPtr wParam, IntPtr lParam)
    {
        if (code >= 0 && (wParam == (IntPtr)WM_KEYDOWN || wParam == (IntPtr)WM_SYSKEYDOWN))
        {
            int key = Marshal.ReadInt32(lParam);

            // Samakan Shift/Ctrl/Alt kiri-kanan menjadi kode umum.
            key = key switch
            {
                0xA0 or 0xA1 => 0x10,
                0xA2 or 0xA3 => 0x11,
                0xA4 or 0xA5 => 0x12,
                _ => key
            };

            KeyPressed?.Invoke(key);
        }

        return CallNextHookEx(hook, code, wParam, lParam);
    }

    public void Dispose() => Stop();
}
