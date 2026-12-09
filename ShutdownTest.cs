using System;
using System.Runtime.InteropServices;

internal static class ShutdownTest
{
    [StructLayout(LayoutKind.Sequential)]
    private struct LUID { public uint LowPart; public int HighPart; }
    [StructLayout(LayoutKind.Sequential)]
    private struct LUID_AND_ATTRIBUTES { public LUID Luid; public uint Attributes; }
    [StructLayout(LayoutKind.Sequential)]
    private struct TOKEN_PRIVILEGES { public uint PrivilegeCount; public LUID_AND_ATTRIBUTES Privilege; }

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool OpenProcessToken(IntPtr h, uint acc, out IntPtr token);
    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool LookupPrivilegeValue(string host, string name, out LUID luid);
    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool AdjustTokenPrivileges(IntPtr token, bool disableAll, ref TOKEN_PRIVILEGES tp, int len, IntPtr prev, IntPtr ret);
    [DllImport("kernel32.dll")]
    private static extern IntPtr GetCurrentProcess();
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool ExitWindowsEx(uint uFlags, uint dwReason);
    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool InitiateSystemShutdownEx(string machine, string message, uint timeout, bool force, bool reboot, uint reason);
    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool AbortSystemShutdown(string machine);

    private static void EnableShutdown()
    {
        IntPtr token;
        OpenProcessToken(GetCurrentProcess(), 0x20 | 0x8, out token);
        LUID luid;
        LookupPrivilegeValue(null, "SeShutdownPrivilege", out luid);
        TOKEN_PRIVILEGES tp = new TOKEN_PRIVILEGES();
        tp.PrivilegeCount = 1;
        tp.Privilege.Luid = luid;
        tp.Privilege.Attributes = 0x2;
        AdjustTokenPrivileges(token, false, ref tp, 0, IntPtr.Zero, IntPtr.Zero);
    }

    private static int Main(string[] args)
    {
        if (args.Length == 0) { Console.WriteLine("usage: --exit | --init | --abort"); return 2; }
        if (args[0] == "--abort")
        {
            bool a = AbortSystemShutdown(null);
            Console.WriteLine("AbortSystemShutdown=" + a + " err=" + Marshal.GetLastWin32Error());
            return a ? 0 : 1;
        }
        EnableShutdown();
        if (args[0] == "--exit")
        {
            bool r = ExitWindowsEx(0x00000008, 0x500ff); // EWX_POWEROFF
            Console.WriteLine("ExitWindowsEx=" + r + " err=" + Marshal.GetLastWin32Error());
            return r ? 0 : 1;
        }
        if (args[0] == "--init")
        {
            uint timeout = args.Length > 1 ? uint.Parse(args[1]) : 60;
            bool r = InitiateSystemShutdownEx(null, "ShutdownGuard self-test - please ignore", timeout, false, false, 0x500ff);
            Console.WriteLine("InitiateSystemShutdownEx=" + r + " err=" + Marshal.GetLastWin32Error());
            return r ? 0 : 1;
        }
        return 2;
    }
}
