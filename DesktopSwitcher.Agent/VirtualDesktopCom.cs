using System.Runtime.InteropServices;

namespace DesktopSwitcher.Agent;

internal static class VirtualDesktopCom
{
    private static readonly Guid ImmersiveShellClsid = new("C2F03A33-21F5-47FA-B4BB-156362A2F239");
    private static readonly Guid VirtualDesktopManagerInternalServiceId = new("C5E0CDCA-7B6E-41B2-9FC4-D93975CC467B");
    private static readonly Guid VirtualDesktopManagerInternalInterfaceId = new("53F5CA0B-158F-4124-900C-057158060B27");

    public static ComReleaser<IVirtualDesktopManagerInternal> CreateManager()
    {
        var shellType = Type.GetTypeFromCLSID(ImmersiveShellClsid, throwOnError: true)!;
        var shell = Activator.CreateInstance(shellType)!;

        try
        {
            var serviceProvider = (IServiceProvider)shell;
            var serviceId = VirtualDesktopManagerInternalServiceId;
            var interfaceId = VirtualDesktopManagerInternalInterfaceId;
            var result = serviceProvider.QueryService(ref serviceId, ref interfaceId, out var pointer);

            if (result != 0)
            {
                Marshal.ThrowExceptionForHR(result);
            }

            try
            {
                var manager = (IVirtualDesktopManagerInternal)Marshal.GetObjectForIUnknown(pointer);
                return new ComReleaser<IVirtualDesktopManagerInternal>(manager);
            }
            finally
            {
                Marshal.Release(pointer);
            }
        }
        finally
        {
            Marshal.ReleaseComObject(shell);
        }
    }

    [ComImport]
    [Guid("6D5140C1-7436-11CE-8034-00AA006009FA")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IServiceProvider
    {
        [PreserveSig]
        int QueryService(ref Guid guidService, ref Guid riid, out IntPtr ppvObject);
    }
}

[ComImport]
[Guid("3F07F4BE-B107-441A-AF0F-39D82529072C")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IVirtualDesktop
{
    [return: MarshalAs(UnmanagedType.Bool)]
    bool IsViewVisible(IntPtr view);

    Guid GetId();
}

[ComImport]
[Guid("53F5CA0B-158F-4124-900C-057158060B27")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IVirtualDesktopManagerInternal
{
    int GetCount();
    void MoveViewToDesktop(IntPtr view, IVirtualDesktop desktop);

    [return: MarshalAs(UnmanagedType.Bool)]
    bool CanViewMoveDesktops(IntPtr view);

    IVirtualDesktop GetCurrentDesktop();
    IObjectArray GetDesktops();
    IVirtualDesktop GetAdjacentDesktop(IVirtualDesktop from, int direction);
    void SwitchDesktop(IVirtualDesktop desktop);
    IVirtualDesktop CreateDesktopW();
    void RemoveDesktop(IVirtualDesktop desktop, IVirtualDesktop fallback);
    IVirtualDesktop FindDesktop(ref Guid desktopId);
}

[ComImport]
[Guid("92CA9DCD-5622-4BBA-A805-5E9F541BD8C9")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IObjectArray
{
    void GetCount(out uint count);
    void GetAt(uint index, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out object obj);
}

internal sealed class ComReleaser<T> : IDisposable
    where T : class
{
    public ComReleaser(T value)
    {
        Value = value;
    }

    public T Value { get; }

    public void Dispose()
    {
        if (Marshal.IsComObject(Value))
        {
            Marshal.ReleaseComObject(Value);
        }
    }
}
