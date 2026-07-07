using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using DesktopSwitcher.Shared;

namespace DesktopSwitcher.Service;

internal sealed class UserSessionAgentLauncher
{
    private const int WtsActive = 0;
    private const uint MaximumAllowed = 0x02000000;
    private const int SecurityIdentification = 1;
    private const int TokenPrimary = 1;
    private const int TokenLinkedToken = 19;
    private const uint CreateNoWindow = 0x08000000;
    private const uint CreateUnicodeEnvironment = 0x00000400;

    private readonly string _agentPath;
    private readonly string _agentProcessName;
    private readonly Dictionary<int, DateTimeOffset> _lastLaunchFailureBySession = [];

    public UserSessionAgentLauncher(string agentPath)
    {
        _agentPath = agentPath;
        _agentProcessName = Path.GetFileNameWithoutExtension(agentPath);
    }

    public void EnsureAgentInActiveSessions()
    {
        if (!File.Exists(_agentPath))
        {
            ErrorLog.Error($"Agent executable was not found at '{_agentPath}'.");
            return;
        }

        foreach (var sessionId in GetActiveSessionIds())
        {
            if (IsAgentRunningInSession(sessionId))
            {
                continue;
            }

            try
            {
                LaunchAgentInSession(sessionId);
                _lastLaunchFailureBySession.Remove(sessionId);
            }
            catch (Exception ex)
            {
                if (ShouldLogLaunchFailure(sessionId))
                {
                    ErrorLog.Error($"Failed to launch DesktopSwitcher agent in session {sessionId}.", ex);
                }
            }
        }
    }

    private bool ShouldLogLaunchFailure(int sessionId)
    {
        var now = DateTimeOffset.Now;
        if (_lastLaunchFailureBySession.TryGetValue(sessionId, out var lastFailure) && now - lastFailure < TimeSpan.FromMinutes(1))
        {
            return false;
        }

        _lastLaunchFailureBySession[sessionId] = now;
        return true;
    }

    private static IEnumerable<int> GetActiveSessionIds()
    {
        if (!WTSEnumerateSessions(IntPtr.Zero, 0, 1, out var sessionsPointer, out var sessionCount))
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), "WTSEnumerateSessions failed.");
        }

        try
        {
            var size = Marshal.SizeOf<WTS_SESSION_INFO>();
            for (var i = 0; i < sessionCount; i++)
            {
                var current = IntPtr.Add(sessionsPointer, i * size);
                var session = Marshal.PtrToStructure<WTS_SESSION_INFO>(current);

                if ((int)session.State == WtsActive)
                {
                    yield return session.SessionId;
                }
            }
        }
        finally
        {
            WTSFreeMemory(sessionsPointer);
        }
    }

    private bool IsAgentRunningInSession(int sessionId)
    {
        foreach (var process in Process.GetProcessesByName(_agentProcessName))
        {
            using (process)
            {
                try
                {
                    if (process.SessionId == sessionId)
                    {
                        return true;
                    }
                }
                catch
                {
                    // Ignore processes that exit or deny metadata access while scanning.
                }
            }
        }

        return false;
    }

    private void LaunchAgentInSession(int sessionId)
    {
        if (!WTSQueryUserToken(sessionId, out var userToken))
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), "WTSQueryUserToken failed.");
        }

        var primaryToken = IntPtr.Zero;
        var launchToken = IntPtr.Zero;
        var environment = IntPtr.Zero;

        try
        {
            launchToken = GetLinkedTokenOrOriginal(userToken);

            if (!DuplicateTokenEx(launchToken, MaximumAllowed, IntPtr.Zero, SecurityIdentification, TokenPrimary, out primaryToken))
            {
                throw new Win32Exception(Marshal.GetLastWin32Error(), "DuplicateTokenEx failed.");
            }

            if (!CreateEnvironmentBlock(out environment, primaryToken, false))
            {
                throw new Win32Exception(Marshal.GetLastWin32Error(), "CreateEnvironmentBlock failed.");
            }

            var startupInfo = new STARTUPINFO
            {
                cb = Marshal.SizeOf<STARTUPINFO>(),
                lpDesktop = @"winsta0\default"
            };

            var commandLine = new StringBuilder($"\"{_agentPath}\"");

            if (!CreateProcessAsUser(
                primaryToken,
                _agentPath,
                commandLine,
                IntPtr.Zero,
                IntPtr.Zero,
                false,
                CreateNoWindow | CreateUnicodeEnvironment,
                environment,
                Path.GetDirectoryName(_agentPath),
                ref startupInfo,
                out var processInformation))
            {
                throw new Win32Exception(Marshal.GetLastWin32Error(), "CreateProcessAsUser failed.");
            }

            CloseHandle(processInformation.hThread);
            CloseHandle(processInformation.hProcess);
        }
        finally
        {
            if (environment != IntPtr.Zero)
            {
                DestroyEnvironmentBlock(environment);
            }

            if (primaryToken != IntPtr.Zero)
            {
                CloseHandle(primaryToken);
            }

            if (launchToken != IntPtr.Zero && launchToken != userToken)
            {
                CloseHandle(launchToken);
            }

            CloseHandle(userToken);
        }
    }

    private static IntPtr GetLinkedTokenOrOriginal(IntPtr userToken)
    {
        var size = Marshal.SizeOf<TOKEN_LINKED_TOKEN>();
        var buffer = Marshal.AllocHGlobal(size);

        try
        {
            if (!GetTokenInformation(userToken, TokenLinkedToken, buffer, size, out _))
            {
                return userToken;
            }

            var linkedToken = Marshal.PtrToStructure<TOKEN_LINKED_TOKEN>(buffer);
            return linkedToken.LinkedToken == IntPtr.Zero ? userToken : linkedToken.LinkedToken;
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WTS_SESSION_INFO
    {
        public int SessionId;
        public string pWinStationName;
        public WTS_CONNECTSTATE_CLASS State;
    }

    private enum WTS_CONNECTSTATE_CLASS
    {
        WTSActive,
        WTSConnected,
        WTSConnectQuery,
        WTSShadow,
        WTSDisconnected,
        WTSIdle,
        WTSListen,
        WTSReset,
        WTSDown,
        WTSInit
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct STARTUPINFO
    {
        public int cb;
        public string? lpReserved;
        public string? lpDesktop;
        public string? lpTitle;
        public int dwX;
        public int dwY;
        public int dwXSize;
        public int dwYSize;
        public int dwXCountChars;
        public int dwYCountChars;
        public int dwFillAttribute;
        public int dwFlags;
        public short wShowWindow;
        public short cbReserved2;
        public IntPtr lpReserved2;
        public IntPtr hStdInput;
        public IntPtr hStdOutput;
        public IntPtr hStdError;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PROCESS_INFORMATION
    {
        public IntPtr hProcess;
        public IntPtr hThread;
        public int dwProcessId;
        public int dwThreadId;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct TOKEN_LINKED_TOKEN
    {
        public IntPtr LinkedToken;
    }

    [DllImport("wtsapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool WTSEnumerateSessions(
        IntPtr hServer,
        int reserved,
        int version,
        out IntPtr ppSessionInfo,
        out int pCount);

    [DllImport("wtsapi32.dll")]
    private static extern void WTSFreeMemory(IntPtr pMemory);

    [DllImport("wtsapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool WTSQueryUserToken(int sessionId, out IntPtr token);

    [DllImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DuplicateTokenEx(
        IntPtr hExistingToken,
        uint dwDesiredAccess,
        IntPtr lpTokenAttributes,
        int impersonationLevel,
        int tokenType,
        out IntPtr phNewToken);

    [DllImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetTokenInformation(
        IntPtr tokenHandle,
        int tokenInformationClass,
        IntPtr tokenInformation,
        int tokenInformationLength,
        out int returnLength);

    [DllImport("userenv.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CreateEnvironmentBlock(out IntPtr lpEnvironment, IntPtr hToken, bool bInherit);

    [DllImport("userenv.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyEnvironmentBlock(IntPtr lpEnvironment);

    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CreateProcessAsUser(
        IntPtr hToken,
        string? lpApplicationName,
        StringBuilder lpCommandLine,
        IntPtr lpProcessAttributes,
        IntPtr lpThreadAttributes,
        bool bInheritHandles,
        uint dwCreationFlags,
        IntPtr lpEnvironment,
        string? lpCurrentDirectory,
        ref STARTUPINFO lpStartupInfo,
        out PROCESS_INFORMATION lpProcessInformation);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(IntPtr hObject);
}
