using System.Diagnostics;
using DesktopSwitcher.Shared;

namespace DesktopSwitcher.Agent;

internal static class AppMain
{
    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            if (TryHandleCommand(args))
            {
                return 0;
            }

            using var mutex = new Mutex(
                initiallyOwned: true,
                name: $@"Local\DesktopSwitcher.Agent.{Process.GetCurrentProcess().SessionId}",
                createdNew: out var createdNew);

            if (!createdNew)
            {
                return 0;
            }

            ApplicationConfiguration.Initialize();
            Application.Run(new HotkeyWindow());
            return 0;
        }
        catch (Exception ex)
        {
            ErrorLog.Error("DesktopSwitcher agent crashed.", ex);
            return 1;
        }
    }

    private static bool TryHandleCommand(string[] args)
    {
        if (args.Length == 0)
        {
            return false;
        }

        if (args.Any(arg => string.Equals(arg, "--next", StringComparison.OrdinalIgnoreCase)))
        {
            DesktopNavigation.MoveNext();
            return true;
        }

        if (args.Any(arg => string.Equals(arg, "--previous", StringComparison.OrdinalIgnoreCase)))
        {
            DesktopNavigation.MovePrevious();
            return true;
        }

        var switchArg = args.FirstOrDefault(arg => arg.StartsWith("--switch=", StringComparison.OrdinalIgnoreCase));
        if (switchArg is not null && int.TryParse(switchArg["--switch=".Length..], out var desktopNumber))
        {
            DesktopNavigation.SwitchToDesktop(desktopNumber - 1);
            return true;
        }

        ErrorLog.Error($"Unknown DesktopSwitcher.Agent command-line arguments: {string.Join(" ", args)}");
        return true;
    }
}
