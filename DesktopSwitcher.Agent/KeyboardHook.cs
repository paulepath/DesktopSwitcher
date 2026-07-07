using System.Diagnostics;
using System.Runtime.InteropServices;
using DesktopSwitcher.Shared;

namespace DesktopSwitcher.Agent;

internal sealed class KeyboardHook : IDisposable
{
    private readonly Dictionary<int, HotkeyDefinition> _hotkeysByVirtualKey;
    private readonly Action<HotkeyDefinition> _handleHotkey;
    private readonly HashSet<int> _handledKeysDown = [];
    private readonly NativeMethods.LowLevelKeyboardProc _callback;
    private IntPtr _hookHandle;

    public KeyboardHook(IEnumerable<HotkeyDefinition> hotkeys, Action<HotkeyDefinition> handleHotkey)
    {
        _hotkeysByVirtualKey = hotkeys.ToDictionary(hotkey => hotkey.VirtualKey);
        _handleHotkey = handleHotkey;
        _callback = HookCallback;
    }

    public bool Start()
    {
        using var process = Process.GetCurrentProcess();
        using var module = process.MainModule;
        var moduleHandle = NativeMethods.GetModuleHandleW(module?.ModuleName);

        _hookHandle = NativeMethods.SetWindowsHookExW(
            NativeMethods.WH_KEYBOARD_LL,
            _callback,
            moduleHandle,
            0);

        if (_hookHandle != IntPtr.Zero)
        {
            return true;
        }

        ErrorLog.Error($"Failed to install low-level keyboard hook. Win32 error: {Marshal.GetLastPInvokeError()}.");
        return false;
    }

    public void Dispose()
    {
        if (_hookHandle != IntPtr.Zero)
        {
            NativeMethods.UnhookWindowsHookEx(_hookHandle);
            _hookHandle = IntPtr.Zero;
        }
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode < 0)
        {
            return NativeMethods.CallNextHookEx(_hookHandle, nCode, wParam, lParam);
        }

        var message = wParam.ToInt32();
        var keyboard = Marshal.PtrToStructure<NativeMethods.KBDLLHOOKSTRUCT>(lParam);
        var virtualKey = unchecked((int)keyboard.vkCode);
        var hotkeyVirtualKey = NormalizeVirtualKey(virtualKey, keyboard.flags);

        if (message is NativeMethods.WM_KEYUP or NativeMethods.WM_SYSKEYUP)
        {
            _handledKeysDown.Remove(hotkeyVirtualKey);
            return NativeMethods.CallNextHookEx(_hookHandle, nCode, wParam, lParam);
        }

        if (message is not NativeMethods.WM_KEYDOWN and not NativeMethods.WM_SYSKEYDOWN)
        {
            return NativeMethods.CallNextHookEx(_hookHandle, nCode, wParam, lParam);
        }

        if (!_hotkeysByVirtualKey.TryGetValue(hotkeyVirtualKey, out var hotkey) || !IsCtrlAltDown())
        {
            return NativeMethods.CallNextHookEx(_hookHandle, nCode, wParam, lParam);
        }

        if (_handledKeysDown.Add(hotkeyVirtualKey))
        {
            _handleHotkey(hotkey);
        }

        return new IntPtr(1);
    }

    private static bool IsCtrlAltDown()
    {
        return IsKeyDown(NativeMethods.VK_CONTROL) && IsKeyDown(NativeMethods.VK_MENU);
    }

    private static bool IsKeyDown(int virtualKey)
    {
        return (NativeMethods.GetAsyncKeyState(virtualKey) & unchecked((short)0x8000)) != 0;
    }

    private static int NormalizeVirtualKey(int virtualKey, uint flags)
    {
        const uint extendedKeyFlag = 0x01;

        if ((flags & extendedKeyFlag) != 0)
        {
            return virtualKey;
        }

        return virtualKey switch
        {
            0x23 => 0x61, // Numpad 1 with Num Lock off reports End.
            0x28 => 0x62, // Numpad 2 with Num Lock off reports Down.
            0x22 => 0x63, // Numpad 3 with Num Lock off reports Page Down.
            0x25 => 0x64, // Numpad 4 with Num Lock off reports Left.
            0x0C => 0x65, // Numpad 5 with Num Lock off reports Clear.
            0x27 => 0x66, // Numpad 6 with Num Lock off reports Right.
            0x24 => 0x67, // Numpad 7 with Num Lock off reports Home.
            0x26 => 0x68, // Numpad 8 with Num Lock off reports Up.
            0x21 => 0x69, // Numpad 9 with Num Lock off reports Page Up.
            _ => virtualKey
        };
    }

}
