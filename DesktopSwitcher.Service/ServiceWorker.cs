using DesktopSwitcher.Shared;

namespace DesktopSwitcher.Service;

internal static class ServiceWorker
{
    public static async Task RunAsync(CancellationToken cancellationToken)
    {
        var agentPath = GetAgentPath();
        var launcher = new UserSessionAgentLauncher(agentPath);

        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                launcher.EnsureAgentInActiveSessions();
            }
            catch (Exception ex)
            {
                ErrorLog.Error("Failed while ensuring DesktopSwitcher agents are running.", ex);
            }

            await Task.Delay(TimeSpan.FromSeconds(5), cancellationToken).ConfigureAwait(false);
        }
    }

    private static string GetAgentPath()
    {
        var overridePath = Environment.GetEnvironmentVariable("DESKTOP_SWITCHER_AGENT_PATH");
        if (!string.IsNullOrWhiteSpace(overridePath))
        {
            return overridePath;
        }

        return Path.Combine(AppContext.BaseDirectory, "DesktopSwitcher.Agent.exe");
    }
}
