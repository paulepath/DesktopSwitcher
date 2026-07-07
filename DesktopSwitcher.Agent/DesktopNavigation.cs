using System.Diagnostics;
using System.Runtime.InteropServices;
using DesktopSwitcher.Shared;
using Microsoft.Win32;

namespace DesktopSwitcher.Agent;

internal static class DesktopNavigation
{
    private const string VirtualDesktopsKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\VirtualDesktops";
    private const string SessionInfoKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\SessionInfo";
    private const string DesktopIdsValueName = "VirtualDesktopIDs";
    private const string CurrentDesktopValueName = "CurrentVirtualDesktop";
    private const int AdjacentDesktopLeft = 3;
    private const int AdjacentDesktopRight = 4;
    private static readonly Guid VirtualDesktopInterfaceId = new("3F07F4BE-B107-441A-AF0F-39D82529072C");

    public static int? SwitchToDesktop(int zeroBasedIndex)
    {
        try
        {
            using var manager = VirtualDesktopCom.CreateManager();
            var desktops = manager.Value.GetDesktops();
            desktops.GetCount(out var desktopCount);

            if (zeroBasedIndex < 0 || zeroBasedIndex >= desktopCount)
            {
                ErrorLog.Error($"Requested desktop {zeroBasedIndex + 1}, but only {desktopCount} virtual desktop(s) exist.");
                return null;
            }

            var interfaceId = VirtualDesktopInterfaceId;
            desktops.GetAt((uint)zeroBasedIndex, ref interfaceId, out var desktopObject);
            manager.Value.SwitchDesktop((IVirtualDesktop)desktopObject);
            return zeroBasedIndex + 1;
        }
        catch (Exception ex)
        {
            ErrorLog.Error($"Failed to switch to desktop {zeroBasedIndex + 1}.", ex);
            return null;
        }
    }

    public static int? MovePrevious()
    {
        try
        {
            return MoveAdjacent(AdjacentDesktopLeft);
        }
        catch (Exception ex)
        {
            ErrorLog.Error("Failed to switch to the previous desktop.", ex);
            return null;
        }
    }

    public static int? MoveNext()
    {
        try
        {
            return MoveAdjacent(AdjacentDesktopRight);
        }
        catch (Exception ex)
        {
            ErrorLog.Error("Failed to switch to the next desktop.", ex);
            return null;
        }
    }

    private static List<Guid> GetDesktopIds()
    {
        using var key = Registry.CurrentUser.OpenSubKey(VirtualDesktopsKey);
        var value = key?.GetValue(DesktopIdsValueName) as byte[];

        if (value is null || value.Length < 16 || value.Length % 16 != 0)
        {
            return [];
        }

        var ids = new List<Guid>(value.Length / 16);
        for (var offset = 0; offset < value.Length; offset += 16)
        {
            ids.Add(new Guid(value.AsSpan(offset, 16)));
        }

        return ids;
    }

    private static Guid? GetCurrentDesktopId()
    {
        var sessionId = Process.GetCurrentProcess().SessionId;
        var sessionDesktopKey = $@"{SessionInfoKey}\{sessionId}\VirtualDesktops";

        using var key = Registry.CurrentUser.OpenSubKey(sessionDesktopKey);
        var value = key?.GetValue(CurrentDesktopValueName) as byte[];

        if (value is { Length: 16 })
        {
            return new Guid(value);
        }

        using var fallbackKey = Registry.CurrentUser.OpenSubKey(VirtualDesktopsKey);
        value = fallbackKey?.GetValue(CurrentDesktopValueName) as byte[];

        return value is { Length: 16 } ? new Guid(value) : null;
    }

    private static int? MoveAdjacent(int direction)
    {
        using var manager = VirtualDesktopCom.CreateManager();
        var current = manager.Value.GetCurrentDesktop();

        try
        {
            var target = manager.Value.GetAdjacentDesktop(current, direction);
            manager.Value.SwitchDesktop(target);
            return GetDesktopNumber(manager.Value, target.GetId());
        }
        catch (COMException ex) when ((uint)ex.HResult == 0x80070057)
        {
            // Already at the first/last desktop. Stop at the edge.
            return GetDesktopNumber(manager.Value, current.GetId());
        }
    }

    private static int? GetDesktopNumber(IVirtualDesktopManagerInternal manager, Guid desktopId)
    {
        var desktops = manager.GetDesktops();
        desktops.GetCount(out var desktopCount);

        for (uint i = 0; i < desktopCount; i++)
        {
            var interfaceId = VirtualDesktopInterfaceId;
            desktops.GetAt(i, ref interfaceId, out var desktopObject);

            if (((IVirtualDesktop)desktopObject).GetId() == desktopId)
            {
                return (int)i + 1;
            }
        }

        return null;
    }
}
