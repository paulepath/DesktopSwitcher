using DesktopSwitcher.Shared;

namespace DesktopSwitcher.Service;

internal static class AppMain
{
    private const string ServiceName = "EPathDesktopSwitcher";

    private static int Main(string[] args)
    {
        try
        {
            if (args.Any(arg => string.Equals(arg, "--console", StringComparison.OrdinalIgnoreCase)))
            {
                using var cts = new CancellationTokenSource();
                Console.CancelKeyPress += (_, eventArgs) =>
                {
                    eventArgs.Cancel = true;
                    cts.Cancel();
                };

                try
                {
                    ServiceWorker.RunAsync(cts.Token).GetAwaiter().GetResult();
                }
                catch (OperationCanceledException)
                {
                    return 0;
                }

                return 0;
            }

            WindowsServiceHost.Run(ServiceName, ServiceWorker.RunAsync);
            return 0;
        }
        catch (Exception ex)
        {
            ErrorLog.Error("DesktopSwitcher service crashed.", ex);
            return 1;
        }
    }
}
