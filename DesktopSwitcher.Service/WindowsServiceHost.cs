using System.Runtime.InteropServices;
using DesktopSwitcher.Shared;

namespace DesktopSwitcher.Service;

internal static class WindowsServiceHost
{
    private const int ServiceWin32OwnProcess = 0x00000010;
    private const int ServiceAcceptStop = 0x00000001;
    private const int ServiceAcceptShutdown = 0x00000004;
    private const int ServiceControlStop = 0x00000001;
    private const int ServiceControlShutdown = 0x00000005;
    private const int ServiceStopped = 0x00000001;
    private const int ServiceStartPending = 0x00000002;
    private const int ServiceStopPending = 0x00000003;
    private const int ServiceRunning = 0x00000004;

    private static string _serviceName = "";
    private static Func<CancellationToken, Task> _worker = _ => Task.CompletedTask;
    private static ServiceMainDelegate? _serviceMainDelegate;
    private static ServiceControlHandlerDelegate? _controlHandlerDelegate;
    private static IntPtr _statusHandle;
    private static CancellationTokenSource? _cancellationTokenSource;
    private static SERVICE_STATUS _status;

    public static void Run(string serviceName, Func<CancellationToken, Task> worker)
    {
        _serviceName = serviceName;
        _worker = worker;
        _serviceMainDelegate = ServiceMain;
        _controlHandlerDelegate = ControlHandler;

        var serviceTable = new[]
        {
            new SERVICE_TABLE_ENTRY
            {
                lpServiceName = _serviceName,
                lpServiceProc = _serviceMainDelegate
            },
            new SERVICE_TABLE_ENTRY()
        };

        if (!StartServiceCtrlDispatcher(serviceTable))
        {
            throw new InvalidOperationException($"StartServiceCtrlDispatcher failed. Win32 error: {Marshal.GetLastWin32Error()}.");
        }
    }

    private static void ServiceMain(int argc, IntPtr argv)
    {
        _statusHandle = RegisterServiceCtrlHandler(_serviceName, _controlHandlerDelegate!);
        if (_statusHandle == IntPtr.Zero)
        {
            ErrorLog.Error($"RegisterServiceCtrlHandler failed. Win32 error: {Marshal.GetLastWin32Error()}.");
            return;
        }

        SetStatus(ServiceStartPending);
        _cancellationTokenSource = new CancellationTokenSource();

        try
        {
            SetStatus(ServiceRunning);
            _worker(_cancellationTokenSource.Token).GetAwaiter().GetResult();
            SetStatus(ServiceStopped);
        }
        catch (OperationCanceledException)
        {
            SetStatus(ServiceStopped);
        }
        catch (Exception ex)
        {
            ErrorLog.Error("DesktopSwitcher service worker failed.", ex);
            SetStatus(ServiceStopped, win32ExitCode: 1);
        }
    }

    private static void ControlHandler(int control)
    {
        if (control is not ServiceControlStop and not ServiceControlShutdown)
        {
            return;
        }

        SetStatus(ServiceStopPending);
        _cancellationTokenSource?.Cancel();
    }

    private static void SetStatus(int currentState, int win32ExitCode = 0)
    {
        _status.dwServiceType = ServiceWin32OwnProcess;
        _status.dwCurrentState = currentState;
        _status.dwControlsAccepted = currentState == ServiceRunning ? ServiceAcceptStop | ServiceAcceptShutdown : 0;
        _status.dwWin32ExitCode = win32ExitCode;
        _status.dwWaitHint = currentState is ServiceStartPending or ServiceStopPending ? 30000 : 0;

        if (_statusHandle != IntPtr.Zero && !SetServiceStatus(_statusHandle, ref _status))
        {
            ErrorLog.Error($"SetServiceStatus failed. Win32 error: {Marshal.GetLastWin32Error()}.");
        }
    }

    private delegate void ServiceMainDelegate(int argc, IntPtr argv);
    private delegate void ServiceControlHandlerDelegate(int control);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct SERVICE_TABLE_ENTRY
    {
        public string? lpServiceName;
        public ServiceMainDelegate? lpServiceProc;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SERVICE_STATUS
    {
        public int dwServiceType;
        public int dwCurrentState;
        public int dwControlsAccepted;
        public int dwWin32ExitCode;
        public int dwServiceSpecificExitCode;
        public int dwCheckPoint;
        public int dwWaitHint;
    }

    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool StartServiceCtrlDispatcher([In] SERVICE_TABLE_ENTRY[] lpServiceStartTable);

    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr RegisterServiceCtrlHandler(string lpServiceName, ServiceControlHandlerDelegate lpHandlerProc);

    [DllImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetServiceStatus(IntPtr hServiceStatus, ref SERVICE_STATUS lpServiceStatus);
}
