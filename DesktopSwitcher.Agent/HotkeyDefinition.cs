namespace DesktopSwitcher.Agent;

internal enum HotkeyAction
{
    SwitchToDesktop,
    PreviousDesktop,
    NextDesktop
}

internal sealed record HotkeyDefinition(int Id, int VirtualKey, HotkeyAction Action, int? DesktopIndex = null)
{
    public string DisplayName => Action switch
    {
        HotkeyAction.SwitchToDesktop => $"Ctrl + Alt + {DesktopIndex!.Value + 1}",
        HotkeyAction.PreviousDesktop => "Ctrl + Alt + Left",
        HotkeyAction.NextDesktop => "Ctrl + Alt + Right",
        _ => "Unknown"
    };
}
