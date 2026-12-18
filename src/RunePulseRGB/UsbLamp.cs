using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace RunePulseRGB;

// Windows HID output report for the 1038:1500 RGB lamp only.
internal sealed class UsbLamp : IDevice
{
    private SafeFileHandle handle;
    // Returns true while another controller (SteelSeries GG) owns the lamp.
    internal Func<bool> Yield = () => false;

    [DllImport("hid.dll")]
    private static extern void HidD_GetHidGuid(out Guid guid);
    [DllImport("cfgmgr32.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern int CM_Get_Device_Interface_List_SizeW(out int length, ref Guid guid, string id, int flags);
    [DllImport("cfgmgr32.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern int CM_Get_Device_Interface_ListW(ref Guid guid, string id, [Out] char[] paths, int length, int flags);
    [DllImport("kernel32.dll", ExactSpelling = true, CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFileW(string path, uint access, uint share, IntPtr security,
        uint disposition, uint flags, IntPtr template);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool WriteFile(SafeFileHandle file, byte[] data, int length, out int written, IntPtr overlapped);

    internal static bool Matches(string path) =>
        path.StartsWith(@"\\?\hid#vid_1038&pid_1500#", StringComparison.OrdinalIgnoreCase) ||
        path.StartsWith(@"\\?\hid#vid_1038&pid_1500&", StringComparison.OrdinalIgnoreCase);

    internal static string Find()
    {
        HidD_GetHidGuid(out var guid);
        if (CM_Get_Device_Interface_List_SizeW(out int length, ref guid, null, 0) != 0)
            throw new IOException("Could not count HID interfaces.");
        var paths = new char[length];
        if (CM_Get_Device_Interface_ListW(ref guid, null, paths, length, 0) != 0)
            throw new IOException("Could not list HID interfaces.");
        return Array.Find(new string(paths).Split('\0'), Matches);
    }

    internal static byte[] Report(int color)
    {
        var report = new byte[33]; // zero report ID followed by 32 bytes
        report[1] = 7;
        report[3] = (byte)(color >> 16);
        report[4] = (byte)(color >> 8);
        report[5] = (byte)color;
        return report;
    }

    public void Send(int color)
    {
        if (handle == null)
        {
            string path = Find() ?? throw new IOException("No USB RGB lamp (1038:1500) detected.");
            handle = CreateFileW(path, 0x40000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
            if (handle.IsInvalid) throw new Win32Exception(Marshal.GetLastWin32Error());
        }
        var packet = Report(color);
        if (!WriteFile(handle, packet, packet.Length, out int written, IntPtr.Zero))
            throw new Win32Exception(Marshal.GetLastWin32Error());
        if (written != packet.Length) throw new IOException("Incomplete USB RGB report.");
    }

    public void Release(ReleaseBehavior behavior, ReleaseSettings settings)
    {
        // Never paint the fallback over a profile GG is running. Explicit colors still apply.
        int color = behavior == ReleaseBehavior.Automatic && Yield() ? Lights.Idle :
            settings.FinalColor(behavior, needsFallback: true);
        try
        {
            if (color != Lights.Idle && handle != null && !handle.IsInvalid && !handle.IsClosed)
                Send(color);
        }
        finally { handle?.Dispose(); handle = null; }
    }
}
