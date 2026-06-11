using System.ComponentModel;
using System.Runtime.InteropServices;
using TokenCoffee.Core.Power;

namespace TokenCoffee.App.Power;

public sealed class WindowsPowerController : IPowerController
{
    private IntPtr handle = IntPtr.Zero;
    private bool systemRequired;
    private bool displayRequired;

    public void Apply(PowerSessionMode mode)
    {
        var target = WindowsPowerRequestState.From(mode);
        if (!target.RequiresHandle && handle == IntPtr.Zero)
        {
            return;
        }

        EnsureHandle();
        if (target.SystemRequired)
        {
            SetRequest(PowerRequestType.PowerRequestSystemRequired, true);
        }

        SetRequest(PowerRequestType.PowerRequestDisplayRequired, target.DisplayRequired);
        if (!target.SystemRequired)
        {
            SetRequest(PowerRequestType.PowerRequestSystemRequired, false);
        }
    }

    public void Dispose()
    {
        if (handle == IntPtr.Zero)
        {
            return;
        }

        try
        {
            SetRequest(PowerRequestType.PowerRequestDisplayRequired, false);
            SetRequest(PowerRequestType.PowerRequestSystemRequired, false);
        }
        finally
        {
            CloseHandle(handle);
            handle = IntPtr.Zero;
        }
    }

    private void EnsureHandle()
    {
        if (handle != IntPtr.Zero)
        {
            return;
        }

        var reason = "Token Coffee";
        var context = new ReasonContext
        {
            Version = 0,
            Flags = 1,
            Reason = reason
        };
        handle = PowerCreateRequest(ref context);
        if (handle == IntPtr.Zero || handle == new IntPtr(-1))
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not create Windows power request.");
        }
    }

    private void SetRequest(PowerRequestType type, bool enabled)
    {
        var current = type == PowerRequestType.PowerRequestSystemRequired ? systemRequired : displayRequired;
        if (current == enabled)
        {
            return;
        }

        var ok = enabled ? PowerSetRequest(handle, type) : PowerClearRequest(handle, type);
        if (!ok)
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), $"Could not {(enabled ? "set" : "clear")} {type}.");
        }

        if (type == PowerRequestType.PowerRequestSystemRequired)
        {
            systemRequired = enabled;
        }
        else
        {
            displayRequired = enabled;
        }
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr PowerCreateRequest(ref ReasonContext context);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool PowerSetRequest(IntPtr powerRequest, PowerRequestType requestType);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool PowerClearRequest(IntPtr powerRequest, PowerRequestType requestType);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr handle);

    private enum PowerRequestType
    {
        PowerRequestDisplayRequired = 0,
        PowerRequestSystemRequired = 1
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ReasonContext
    {
        public uint Version;
        public uint Flags;

        [MarshalAs(UnmanagedType.LPWStr)]
        public string Reason;
    }
}
