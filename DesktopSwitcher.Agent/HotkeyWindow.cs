using DesktopSwitcher.Shared;

namespace DesktopSwitcher.Agent;

internal sealed class HotkeyWindow : Form
{
    private readonly IReadOnlyList<HotkeyDefinition> _hotkeys;
    private readonly DesktopNumberOverlay _overlay = new();

    public HotkeyWindow()
    {
        ShowInTaskbar = false;
        WindowState = FormWindowState.Minimized;
        FormBorderStyle = FormBorderStyle.FixedToolWindow;
        Opacity = 0;

        _hotkeys = BuildHotkeys();

        _ = Handle;
    }

    protected override void SetVisibleCore(bool value)
    {
        base.SetVisibleCore(false);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);

        bool allRegistered = true;
        const uint MOD_NOREPEAT = 0x4000;
        uint modifiers = NativeMethods.MOD_CONTROL | NativeMethods.MOD_ALT | MOD_NOREPEAT;

        foreach (var hotkey in _hotkeys)
        {
            if (!NativeMethods.RegisterHotKey(Handle, hotkey.Id, modifiers, (uint)hotkey.VirtualKey))
            {
                allRegistered = false;
            }
        }

        if (!allRegistered)
        {
            MessageBox.Show(
                "DesktopSwitcher could not register all its hotkeys, so some Ctrl+Alt desktop switching shortcuts will not work. Ensure no other application is using these hotkeys.",
                "DesktopSwitcher startup warning",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
        foreach (var hotkey in _hotkeys)
        {
            NativeMethods.UnregisterHotKey(Handle, hotkey.Id);
        }

        _overlay.Dispose();
        base.OnHandleDestroyed(e);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == NativeMethods.WM_HOTKEY)
        {
            var id = m.WParam.ToInt32();
            foreach (var hotkey in _hotkeys)
            {
                if (hotkey.Id == id)
                {
                    HandleHotkey(hotkey);
                    break;
                }
            }
        }
        base.WndProc(ref m);
    }

    private void HandleHotkey(HotkeyDefinition hotkey)
    {
        BeginInvoke(() =>
        {
            var desktopNumber = hotkey.Action switch
            {
                HotkeyAction.SwitchToDesktop => DesktopNavigation.SwitchToDesktop(hotkey.DesktopIndex!.Value),
                HotkeyAction.PreviousDesktop => DesktopNavigation.MovePrevious(),
                HotkeyAction.NextDesktop => DesktopNavigation.MoveNext(),
                _ => null
            };

            if (desktopNumber is not null)
            {
                _overlay.ShowDesktopNumber(desktopNumber.Value);
            }
        });
    }

    private static IReadOnlyList<HotkeyDefinition> BuildHotkeys()
    {
        var hotkeys = new List<HotkeyDefinition>();

        for (var i = 0; i < 9; i++)
        {
            hotkeys.Add(new HotkeyDefinition(i + 1, 0x31 + i, HotkeyAction.SwitchToDesktop, i));
            hotkeys.Add(new HotkeyDefinition(i + 11, 0x61 + i, HotkeyAction.SwitchToDesktop, i));
        }

        hotkeys.Add(new HotkeyDefinition(101, NativeMethods.VK_LEFT, HotkeyAction.PreviousDesktop));
        hotkeys.Add(new HotkeyDefinition(102, NativeMethods.VK_RIGHT, HotkeyAction.NextDesktop));

        return hotkeys;
    }
}
