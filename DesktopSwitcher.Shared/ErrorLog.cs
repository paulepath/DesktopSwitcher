using System.Diagnostics;

namespace DesktopSwitcher.Shared;

public static class ErrorLog
{
    private const string AppName = "DesktopSwitcher";

    public static void Error(string message, Exception? exception = null)
    {
        var line = $"{DateTimeOffset.Now:O} ERROR {message}";

        if (exception is not null)
        {
            line += Environment.NewLine + exception;
        }

        foreach (var path in CandidateLogPaths())
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.AppendAllText(path, line + Environment.NewLine);
                return;
            }
            catch
            {
                // Try the next writable location.
            }
        }

        try
        {
            Trace.TraceError(line);
        }
        catch
        {
            // Last-resort logging must never crash the process.
        }
    }

    private static IEnumerable<string> CandidateLogPaths()
    {
        yield return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            AppName,
            "logs",
            $"{AppName}.log");

        yield return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            AppName,
            "logs",
            $"{AppName}.log");
    }
}
