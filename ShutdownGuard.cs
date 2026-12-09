using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.Eventing.Reader;
using System.IO;
using System.Management;
using System.Runtime.InteropServices;
using System.ServiceProcess;
using System.Text;
using System.Threading;
using Microsoft.Win32;

namespace ShutdownGuard
{
    internal static class GLog
    {
        private static readonly object _lock = new object();
        public static readonly string Dir = @"C:\ProgramData\ShutdownGuard";
        public static readonly string FilePath = Path.Combine(Dir, "guard.log");

        public static void Write(string msg)
        {
            try
            {
                Directory.CreateDirectory(Dir);
                string line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") +
                              " [" + Process.GetCurrentProcess().Id + ":" + Process.GetCurrentProcess().ProcessName + "] " +
                              msg + "\r\n";
                lock (_lock)
                {
                    File.AppendAllText(FilePath, line, Encoding.UTF8);
                }
            }
            catch { }
        }
    }

    internal static class Native
    {
        [StructLayout(LayoutKind.Sequential)]
        public struct LUID { public uint LowPart; public int HighPart; }

        [StructLayout(LayoutKind.Sequential)]
        public struct LUID_AND_ATTRIBUTES { public LUID Luid; public uint Attributes; }

        [StructLayout(LayoutKind.Sequential)]
        public struct TOKEN_PRIVILEGES { public uint PrivilegeCount; public LUID_AND_ATTRIBUTES Privilege; }

        [DllImport("advapi32.dll", SetLastError = true)]
        public static extern bool OpenProcessToken(IntPtr ProcessHandle, uint DesiredAccess, out IntPtr TokenHandle);

        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        public static extern bool LookupPrivilegeValue(string lpSystemName, string lpName, out LUID lpLuid);

        [DllImport("advapi32.dll", SetLastError = true)]
        public static extern bool AdjustTokenPrivileges(IntPtr TokenHandle, bool DisableAllPrivileges,
            ref TOKEN_PRIVILEGES NewState, int BufferLength, IntPtr PreviousState, IntPtr ReturnLength);

        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        public static extern bool AbortSystemShutdown(string lpMachineName);

        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        public static extern bool InitiateSystemShutdownEx(string lpMachineName, string lpMessage,
            uint dwTimeout, bool bForceAppsClosed, bool bRebootAfterShutdown, uint dwReason);

        [DllImport("kernel32.dll")]
        public static extern IntPtr GetCurrentProcess();

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, int dwProcessId);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool CloseHandle(IntPtr hObject);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool ReadProcessMemory(IntPtr hProcess, IntPtr lpBaseAddress, byte[] lpBuffer,
            IntPtr nSize, out IntPtr lpNumberOfBytesRead);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool WriteProcessMemory(IntPtr hProcess, IntPtr lpBaseAddress, byte[] lpBuffer,
            IntPtr nSize, out IntPtr lpNumberOfBytesWritten);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern IntPtr VirtualAllocEx(IntPtr hProcess, IntPtr lpAddress, IntPtr dwSize,
            uint flAllocationType, uint flProtect);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool VirtualProtectEx(IntPtr hProcess, IntPtr lpAddress, IntPtr dwSize,
            uint flNewProtect, out uint lpflOldProtect);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool IsWow64Process(IntPtr hProcess, out bool wow64Process);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool FlushInstructionCache(IntPtr hProcess, IntPtr lpBaseAddress, IntPtr dwSize);

        // Window APIs
        public delegate IntPtr WndProcDelegate(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct WNDCLASSEX
        {
            public uint cbSize;
            public uint style;
            public WndProcDelegate lpfnWndProc;
            public int cbClsExtra;
            public int cbWndExtra;
            public IntPtr hInstance;
            public IntPtr hIcon;
            public IntPtr hCursor;
            public IntPtr hbrBackground;
            public string lpszMenuName;
            public string lpszClassName;
            public IntPtr hIconSm;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct MSG
        {
            public IntPtr hwnd;
            public uint message;
            public IntPtr wParam;
            public IntPtr lParam;
            public uint time;
            public int ptX;
            public int ptY;
        }

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        public static extern ushort RegisterClassEx(ref WNDCLASSEX lpwcx);

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        public static extern IntPtr CreateWindowEx(uint dwExStyle, string lpClassName, string lpWindowName,
            uint dwStyle, int x, int y, int nWidth, int nHeight, IntPtr hWndParent, IntPtr hMenu,
            IntPtr hInstance, IntPtr lpParam);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern IntPtr DefWindowProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool DestroyWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern int GetMessage(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax);

        [DllImport("user32.dll")]
        public static extern bool TranslateMessage(ref MSG lpMsg);

        [DllImport("user32.dll")]
        public static extern IntPtr DispatchMessage(ref MSG lpMsg);

        [DllImport("user32.dll")]
        public static extern void PostQuitMessage(int nExitCode);

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        public static extern bool ShutdownBlockReasonCreate(IntPtr hWnd, string pwszReason);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool ShutdownBlockReasonDestroy(IntPtr hWnd);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        public static extern IntPtr GetModuleHandle(string lpModuleName);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool GetLastInputInfo(ref LASTINPUTINFO plii);

        [StructLayout(LayoutKind.Sequential)]
        public struct LASTINPUTINFO { public uint cbSize; public uint dwTime; }

        [DllImport("user32.dll")]
        public static extern void mouse_event(uint dwFlags, int dx, int dy, uint dwData, UIntPtr dwExtraInfo);

        [StructLayout(LayoutKind.Sequential)]
        public struct POINT { public int X; public int Y; }

        [DllImport("user32.dll")]
        public static extern bool GetCursorPos(out POINT lpPoint);

        [DllImport("user32.dll")]
        public static extern bool SetCursorPos(int X, int Y);

        [DllImport("kernel32.dll")]
        public static extern uint SetThreadExecutionState(uint esFlags);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct POWER_REQUEST_CONTEXT
        {
            public uint Version;
            public uint Flags;
            [MarshalAs(UnmanagedType.LPWStr)] public string SimpleReasonString;
        }

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        public static extern IntPtr PowerCreateRequest(ref POWER_REQUEST_CONTEXT context);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool PowerSetRequest(IntPtr powerRequest, int requestType);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool PowerClearRequest(IntPtr powerRequest, int requestType);

        // WTS / CreateProcessAsUser
        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern uint WTSGetActiveConsoleSessionId();

        [DllImport("wtsapi32.dll", SetLastError = true)]
        public static extern bool WTSQueryUserToken(uint SessionId, out IntPtr phToken);

        [DllImport("advapi32.dll", SetLastError = true)]
        public static extern bool DuplicateTokenEx(IntPtr hExistingToken, uint dwDesiredAccess,
            IntPtr lpTokenAttributes, int ImpersonationLevel, int TokenType, out IntPtr phNewToken);

        [DllImport("userenv.dll", SetLastError = true)]
        public static extern bool CreateEnvironmentBlock(out IntPtr lpEnvironment, IntPtr hToken, bool bInherit);

        [DllImport("userenv.dll", SetLastError = true)]
        public static extern bool DestroyEnvironmentBlock(IntPtr lpEnvironment);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct STARTUPINFO
        {
            public int cb;
            public string lpReserved;
            public string lpDesktop;
            public string lpTitle;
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
        public struct PROCESS_INFORMATION
        {
            public IntPtr hProcess;
            public IntPtr hThread;
            public int dwProcessId;
            public int dwThreadId;
        }

        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        public static extern bool CreateProcessAsUser(IntPtr hToken, string lpApplicationName, string lpCommandLine,
            IntPtr lpProcessAttributes, IntPtr lpThreadAttributes, bool bInheritHandles, uint dwCreationFlags,
            IntPtr lpEnvironment, string lpCurrentDirectory, ref STARTUPINFO lpStartupInfo,
            out PROCESS_INFORMATION lpProcessInformation);
    }

    internal static class Guard
    {
        public static readonly string Dir = @"C:\ProgramData\ShutdownGuard";
        public static readonly string DisableFlag = Path.Combine(Dir, "disable.flag");
        public static readonly string AllowShutdownFlag = Path.Combine(Dir, "allow-shutdown.flag");
        private static volatile bool _running;
        private static EventLogWatcher _eventWatcher;
        private static ManagementEventWatcher _procWatcher;
        private static readonly List<Thread> _threads = new List<Thread>();
        private static readonly Dictionary<int, string> _patched = new Dictionary<int, string>();
        private static readonly object _patchLock = new object();
        private static Native.WndProcDelegate _wndProcDelegate;

        public static bool Disabled { get { try { return File.Exists(DisableFlag); } catch { return false; } } }

        public static bool EnablePrivilege(string name)
        {
            try
            {
                IntPtr token;
                if (!Native.OpenProcessToken(Native.GetCurrentProcess(), 0x0020 | 0x0008, out token)) return false;
                Native.LUID luid;
                if (!Native.LookupPrivilegeValue(null, name, out luid)) { Native.CloseHandle(token); return false; }
                Native.TOKEN_PRIVILEGES tp = new Native.TOKEN_PRIVILEGES();
                tp.PrivilegeCount = 1;
                tp.Privilege.Luid = luid;
                tp.Privilege.Attributes = 0x0002; // SE_PRIVILEGE_ENABLED
                bool ok = Native.AdjustTokenPrivileges(token, false, ref tp, 0, IntPtr.Zero, IntPtr.Zero);
                Native.CloseHandle(token);
                return ok;
            }
            catch { return false; }
        }

        public static void Start()
        {
            _running = true;
            GLog.Write("=== ShutdownGuard service starting ===");
            EnablePrivilege("SeShutdownPrivilege");
            EnablePrivilege("SeDebugPrivilege");
            EnablePrivilege("SeTcbPrivilege");
            EnablePrivilege("SeIncreaseQuotaPrivilege");

            StartThread("event-watcher", EventWatcherThread);
            StartThread("process-watcher", ProcessWatcherThread);
            StartThread("power-enforcer", PowerThread);
            StartThread("iat-patcher", PatchThread);
            StartThread("token-stripper", TokenStripperThread);
            StartThread("session-launcher", SessionLauncherThread);
            StartThread("service-window", WindowThread);
            GLog.Write("ShutdownGuard service started");
        }

        public static void Stop()
        {
            _running = false;
            try { if (_eventWatcher != null) _eventWatcher.Enabled = false; } catch { }
            try { if (_procWatcher != null) _procWatcher.Stop(); } catch { }
            GLog.Write("=== ShutdownGuard service stopping ===");
        }

        private static void StartThread(string name, ThreadStart body)
        {
            Thread t = new Thread(body);
            t.IsBackground = true;
            t.Name = name;
            _threads.Add(t);
            t.Start();
        }

        private static void EventWatcherThread()
        {
            while (_running)
            {
                try
                {
                    EventLogQuery query = new EventLogQuery("System", PathType.LogName, "*[System[(EventID=1074)]]");
                    _eventWatcher = new EventLogWatcher(query);
                    _eventWatcher.EventRecordWritten += new EventHandler<EventRecordWrittenEventArgs>(OnShutdownEvent);
                    _eventWatcher.Enabled = true;
                    GLog.Write("event watcher enabled (System/1074)");
                    while (_running) Thread.Sleep(1000);
                }
                catch (Exception ex)
                {
                    GLog.Write("event watcher error: " + ex.Message);
                    Thread.Sleep(5000);
                }
            }
        }

        private static void OnShutdownEvent(object sender, EventRecordWrittenEventArgs e)
        {
            try
            {
                if (e.EventRecord == null) return;
                string xml = e.EventRecord.ToXml();
                if (xml.Length > 4000) xml = xml.Substring(0, 4000);
                GLog.Write("SHUTDOWN-EVENT id=" + e.EventRecord.Id + " " + xml);
                if (Disabled)
                {
                    GLog.Write("disable.flag present -> shutdown allowed");
                    return;
                }
                Thread t = new Thread(delegate ()
                {
                    for (int i = 0; i < 80 && _running; i++)
                    {
                        bool ok = Native.AbortSystemShutdown(null);
                        int err = Marshal.GetLastWin32Error();
                        if (ok)
                        {
                            GLog.Write("AbortSystemShutdown SUCCESS on try " + i);
                            return;
                        }
                        if (i % 10 == 0) GLog.Write("AbortSystemShutdown try " + i + " failed err=" + err);
                        Thread.Sleep(125);
                    }
                    GLog.Write("AbortSystemShutdown gave up");
                });
                t.IsBackground = true;
                t.Start();
            }
            catch (Exception ex) { GLog.Write("OnShutdownEvent error: " + ex.Message); }
        }

        private static void ProcessWatcherThread()
        {
            while (_running)
            {
                try
                {
                    WqlEventQuery query = new WqlEventQuery("SELECT * FROM Win32_ProcessStartTrace");
                    _procWatcher = new ManagementEventWatcher(query);
                    _procWatcher.EventArrived += new EventArrivedEventHandler(OnProcessStart);
                    _procWatcher.Start();
                    GLog.Write("process watcher started");
                    while (_running) Thread.Sleep(1000);
                }
                catch (Exception ex)
                {
                    GLog.Write("process watcher error: " + ex.Message);
                    Thread.Sleep(5000);
                }
            }
        }

        private static void OnProcessStart(object sender, EventArrivedEventArgs e)
        {
            try
            {
                string name = Convert.ToString(e.NewEvent["ProcessName"]);
                int pid = Convert.ToInt32(e.NewEvent["ProcessID"]);
                if (string.IsNullOrEmpty(name)) return;
                if (string.Equals(name, "shutdown.exe", StringComparison.OrdinalIgnoreCase))
                {
                    GLog.Write("shutdown.exe detected pid=" + pid + " (blocking)");
                    if (!Disabled)
                    {
                        try { Process.GetProcessById(pid).Kill(); GLog.Write("shutdown.exe killed pid=" + pid); }
                        catch (Exception ex) { GLog.Write("kill shutdown.exe failed: " + ex.Message); }
                    }
                    return;
                }
                string baseName = Path.GetFileNameWithoutExtension(name).ToLowerInvariant();
                if (IsTargetProcess(baseName))
                {
                    ThreadPool.QueueUserWorkItem(delegate (object state)
                    {
                        Thread.Sleep(50);
                        RemoveShutdownPrivilege(pid, baseName);
                        Thread.Sleep(450);
                        PatchPid(pid, baseName);
                    });
                }
                else
                {
                    ThreadPool.QueueUserWorkItem(delegate (object state)
                    {
                        Thread.Sleep(50);
                        RemoveShutdownPrivilege(pid, baseName);
                    });
                }
            }
            catch { }
        }

        private static bool IsTargetProcess(string name)
        {
            switch (name)
            {
                case "winlogon":
                case "explorer":
                case "clink_agent":
                case "clink_agent_data":
                case "clink_agent_device":
                case "clink_service":
                case "gameviewerservice":
                case "gameviewerserver":
                case "teleagent":
                case "ctyunshutdownplug":
                    return true;
                default:
                    return false;
            }
        }

        private static void PatchThread()
        {
            Thread.Sleep(3000);
            while (_running)
            {
                try
                {
                    if (Disabled) { Thread.Sleep(10000); continue; }
                    uint active = Native.WTSGetActiveConsoleSessionId();
                    foreach (Process p in Process.GetProcesses())
                    {
                        try
                        {
                            if (p.Id == Process.GetCurrentProcess().Id) continue;
                            string nm = p.ProcessName.ToLowerInvariant();
                            if (nm == "system" || nm == "idle" || nm == "registry" || nm == "memcompression" ||
                                nm == "smss" || nm == "csrss" || nm == "wininit" || nm == "services" ||
                                nm == "lsass" || nm == "svchost" || nm == "fontdrvhost" || nm == "msmpeng" ||
                                nm == "shutdownguard") continue;
                            bool inActive = false;
                            try { inActive = (p.SessionId == (int)active); } catch { }
                            if (!inActive && !IsTargetProcess(nm)) continue;
                            lock (_patchLock)
                            {
                                if (_patched.ContainsKey(p.Id)) continue;
                                _patched[p.Id] = nm;
                            }
                            try { RemoveShutdownPrivilege(p.Id, nm); PatchPid(p.Id, nm); }
                            catch (Exception ex) { GLog.Write("patch " + nm + " pid=" + p.Id + " error: " + ex.Message); }
                        }
                        catch { }
                    }
                }
                catch (Exception ex) { GLog.Write("patch thread error: " + ex.Message); }
                Thread.Sleep(10000);
            }
        }

        private static void TokenStripperThread()
        {
            Thread.Sleep(1500);
            while (_running)
            {
                try
                {
                    if (!Disabled)
                    {
                        uint active = Native.WTSGetActiveConsoleSessionId();
                        foreach (Process p in Process.GetProcesses())
                        {
                            try
                            {
                                string nm = p.ProcessName.ToLowerInvariant();
                                if (nm == "system" || nm == "idle" || nm == "registry" || nm == "memcompression" ||
                                    nm == "smss" || nm == "csrss" || nm == "wininit" || nm == "services" ||
                                    nm == "lsass" || nm == "msmpeng" || nm == "shutdownguard" ||
                                    nm == "winlogon" || nm == "fontdrvhost") continue;
                                RemoveShutdownPrivilege(p.Id, nm);
                            }
                            catch { }
                        }
                    }
                }
                catch (Exception ex) { GLog.Write("token stripper error: " + ex.Message); }
                Thread.Sleep(15000);
            }
        }

        private static void RemoveShutdownPrivilege(int pid, string name)
        {
            IntPtr h = IntPtr.Zero;
            IntPtr token = IntPtr.Zero;
            try
            {
                h = Native.OpenProcess(0x0400, false, pid); // PROCESS_QUERY_INFORMATION
                if (h == IntPtr.Zero) return;
                if (!Native.OpenProcessToken(h, 0x0020 | 0x0008, out token)) return;
                Native.LUID luid;
                if (!Native.LookupPrivilegeValue(null, "SeShutdownPrivilege", out luid)) return;
                Native.TOKEN_PRIVILEGES tp = new Native.TOKEN_PRIVILEGES();
                tp.PrivilegeCount = 1;
                tp.Privilege.Luid = luid;
                tp.Privilege.Attributes = 0x0004; // SE_PRIVILEGE_REMOVED
                bool ok = Native.AdjustTokenPrivileges(token, false, ref tp, 0, IntPtr.Zero, IntPtr.Zero);
                int err = Marshal.GetLastWin32Error();
                if (ok && err == 0)
                {
                    lock (_stripped)
                    {
                        if (_stripped.Contains(pid)) return;
                        _stripped.Add(pid);
                    }
                    GLog.Write("REMOVED SeShutdownPrivilege from " + name + " pid=" + pid);
                }
            }
            catch { }
            finally
            {
                if (token != IntPtr.Zero) Native.CloseHandle(token);
                if (h != IntPtr.Zero) Native.CloseHandle(h);
            }
        }

        private static readonly HashSet<int> _stripped = new HashSet<int>();
        private static readonly object _strippedLock = new object();

        private static void PatchPid(int pid, string name)
        {
            IntPtr h = IntPtr.Zero;
            try
            {
                h = Native.OpenProcess(0x1F0FFF, false, pid);
                if (h == IntPtr.Zero)
                {
                    int err = Marshal.GetLastWin32Error();
                    if (err != 5) GLog.Write("patch open " + name + " pid=" + pid + " err=" + err);
                    return;
                }
                bool wow64 = false;
                Native.IsWow64Process(h, out wow64);
                if (wow64) return;
                Process proc = Process.GetProcessById(pid);
                IntPtr baseAddr = proc.MainModule.BaseAddress;
                byte[] dos = ReadRemote(h, baseAddr, 0x40);
                int peOff = BitConverter.ToInt32(dos, 0x3C);
                if (peOff <= 0 || peOff > 0x1000) throw new Exception("bad PE offset");
                byte[] nt = ReadRemote(h, IntPtr.Add(baseAddr, peOff), 24 + 160);
                ushort magic = BitConverter.ToUInt16(nt, 24);
                int dd = 24 + (magic == 0x20B ? 112 : 96);
                if (dd + 16 > nt.Length) throw new Exception("bad optional header");
                uint impRva = BitConverter.ToUInt32(nt, dd + 8);
                if (impRva == 0) return;

                IntPtr boolStub = Native.VirtualAllocEx(h, IntPtr.Zero, (IntPtr)0x1000, 0x3000, 0x40);
                IntPtr ntStub = Native.VirtualAllocEx(h, IntPtr.Zero, (IntPtr)0x1000, 0x3000, 0x40);
                if (boolStub == IntPtr.Zero || ntStub == IntPtr.Zero) throw new Exception("VirtualAllocEx failed");
                WriteRemote(h, boolStub, new byte[] { 0x31, 0xC0, 0xC3 });             // xor eax,eax; ret
                WriteRemote(h, ntStub, new byte[] { 0xB8, 0x22, 0x00, 0x00, 0xC0, 0xC3 }); // mov eax,0xC0000022; ret

                int patched = 0;
                for (int i = 0; i < 512; i++)
                {
                    IntPtr descAddr = IntPtr.Add(baseAddr, (int)impRva + i * 20);
                    byte[] desc = ReadRemote(h, descAddr, 20);
                    uint nameRva = BitConverter.ToUInt32(desc, 12);
                    if (nameRva == 0) break;
                    string dll = ReadAscii(h, IntPtr.Add(baseAddr, (int)nameRva), 128).ToLowerInvariant();
                    uint oft = BitConverter.ToUInt32(desc, 0);
                    uint ft = BitConverter.ToUInt32(desc, 16);
                    if (ft == 0) continue;
                    uint thunkRva = oft != 0 ? oft : ft;
                    for (int j = 0; j < 4096; j++)
                    {
                        long thunk = ReadInt64(h, IntPtr.Add(baseAddr, (int)thunkRva + j * 8));
                        if (thunk == 0) break;
                        if ((thunk & unchecked((long)0x8000000000000000)) != 0) continue;
                        string fn = ReadAscii(h, IntPtr.Add(baseAddr, (int)(thunk & 0x7FFFFFFF) + 2), 128);
                        if (string.IsNullOrEmpty(fn)) continue;
                        IntPtr stub = IntPtr.Zero;
                        if (dll.Contains("user32") && fn == "ExitWindowsEx") stub = boolStub;
                        else if (dll.Contains("wtsapi32") && (fn == "WTSLogoffSession" || fn == "WTSDisconnectSession")) stub = boolStub;
                        else if (dll.Contains("advapi32") && (fn == "InitiateSystemShutdownExW" || fn == "InitiateSystemShutdownExA" ||
                                 fn == "InitiateSystemShutdownW" || fn == "InitiateSystemShutdownA" ||
                                 fn == "InitiateShutdownW" || fn == "InitiateShutdownA")) stub = boolStub;
                        else if (dll.Contains("ntdll") && (fn == "NtShutdownSystem" || fn == "NtSetSystemPowerState")) stub = ntStub;
                        else if (dll.Contains("kernel32") && fn == "SetSystemPowerState") stub = boolStub;
                        if (stub == IntPtr.Zero) continue;
                        IntPtr slot = IntPtr.Add(baseAddr, (int)(ft + j * 8));
                        uint oldProtect;
                        if (Native.VirtualProtectEx(h, slot, (IntPtr)8, 0x04, out oldProtect))
                        {
                            WriteRemote(h, slot, BitConverter.GetBytes(stub.ToInt64()));
                            uint ignore;
                            Native.VirtualProtectEx(h, slot, (IntPtr)8, oldProtect, out ignore);
                            Native.FlushInstructionCache(h, slot, (IntPtr)8);
                            patched++;
                            GLog.Write("  hook " + name + "!" + fn + " in " + dll);
                        }
                    }
                }
                if (patched > 0) GLog.Write("HOOKED " + name + " pid=" + pid + " entries=" + patched);
            }
            catch (Exception ex)
            {
                GLog.Write("PatchPid " + name + " pid=" + pid + " failed: " + ex.Message);
            }
            finally { if (h != IntPtr.Zero) Native.CloseHandle(h); }
        }

        private static byte[] ReadRemote(IntPtr h, IntPtr addr, int len)
        {
            byte[] buf = new byte[len];
            IntPtr read;
            if (!Native.ReadProcessMemory(h, addr, buf, (IntPtr)len, out read)) throw new Exception("ReadProcessMemory err=" + Marshal.GetLastWin32Error());
            return buf;
        }

        private static void WriteRemote(IntPtr h, IntPtr addr, byte[] data)
        {
            IntPtr written;
            if (!Native.WriteProcessMemory(h, addr, data, (IntPtr)data.Length, out written)) throw new Exception("WriteProcessMemory err=" + Marshal.GetLastWin32Error());
        }

        private static long ReadInt64(IntPtr h, IntPtr addr)
        {
            return BitConverter.ToInt64(ReadRemote(h, addr, 8), 0);
        }

        private static string ReadAscii(IntPtr h, IntPtr addr, int max)
        {
            byte[] buf = ReadRemote(h, addr, max);
            int end = Array.IndexOf(buf, (byte)0);
            if (end < 0) end = max;
            return Encoding.ASCII.GetString(buf, 0, end);
        }

        private static void PowerThread()
        {
            int ticks = 0;
            while (_running)
            {
                try
                {
                    if (!Disabled)
                    {
                        bool wasZero = PowerButtonIsZero();
                        bool needFix = !wasZero || (ticks % 120 == 0);
                        if (needFix)
                        {
                            Run("powercfg.exe", "/setacvalueindex SCHEME_CURRENT 4f971e89-eebd-4455-a8de-9e59040e7347 7648efa3-dd9c-4e3e-b566-50f929386280 0");
                            Run("powercfg.exe", "/setdcvalueindex SCHEME_CURRENT 4f971e89-eebd-4455-a8de-9e59040e7347 7648efa3-dd9c-4e3e-b566-50f929386280 0");
                            Run("powercfg.exe", "/setactive SCHEME_CURRENT");
                            Run("powercfg.exe", "/change standby-timeout-ac 0");
                            Run("powercfg.exe", "/change standby-timeout-dc 0");
                            Run("powercfg.exe", "/change hibernate-timeout-ac 0");
                            Run("powercfg.exe", "/change hibernate-timeout-dc 0");
                            Run("powercfg.exe", "/change monitor-timeout-ac 0");
                            Run("powercfg.exe", "/change monitor-timeout-dc 0");
                            Run("powercfg.exe", "/change disk-timeout-ac 0");
                            Run("powercfg.exe", "/change disk-timeout-dc 0");
                            Run("powercfg.exe", "/setacvalueindex SCHEME_CURRENT 4f971e89-eebd-4455-a8de-9e59040e7347 a7066653-8d6c-40a8-910e-a1f54b84c7e5 0");
                            EnsureRegistryZero();
                            if (!wasZero) GLog.Write("POWER BUTTON setting was changed by someone -> restored to Do Nothing");
                        }
                        if (ticks % 120 == 0) ReapplyUserRights();
                    }
                }
                catch (Exception ex) { GLog.Write("power thread error: " + ex.Message); }
                ticks++;
                Thread.Sleep(5000);
            }
        }

        private static bool PowerButtonIsZero()
        {
            try
            {
                using (RegistryKey schemes = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Power\User\PowerSchemes"))
                {
                    if (schemes == null) return false;
                    bool found = false;
                    foreach (string scheme in schemes.GetSubKeyNames())
                    {
                        using (RegistryKey btn = schemes.OpenSubKey(scheme + @"\4f971e89-eebd-4455-a8de-9e59040e7347\7648efa3-dd9c-4e3e-b566-50f929386280"))
                        {
                            if (btn == null) continue;
                            found = true;
                            object ac = btn.GetValue("ACSettingIndex");
                            object dc = btn.GetValue("DCSettingIndex");
                            if (ac == null || dc == null) return false;
                            if (Convert.ToInt32(ac) != 0 || Convert.ToInt32(dc) != 0) return false;
                        }
                    }
                    return found;
                }
            }
            catch { return false; }
        }

        private static void ReapplyUserRights()
        {
            try
            {
                string inf = Path.Combine(Dir, "secpol_guard.inf");
                if (!File.Exists(inf)) return;
                string db = Path.Combine(Dir, "local_guard2.sdb");
                Run("cmd.exe", "/c echo y| secedit /configure /db \"" + db + "\" /cfg \"" + inf + "\" /areas USER_RIGHTS /overwrite >nul 2>&1");
            }
            catch (Exception ex) { GLog.Write("reapply user rights error: " + ex.Message); }
        }

        private static void EnsureRegistryZero()
        {
            try
            {
                using (RegistryKey schemes = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Power\User\PowerSchemes", true))
                {
                    if (schemes == null) return;
                    foreach (string scheme in schemes.GetSubKeyNames())
                    {
                        using (RegistryKey btn = schemes.OpenSubKey(scheme + @"\4f971e89-eebd-4455-a8de-9e59040e7347\7648efa3-dd9c-4e3e-b566-50f929386280", true))
                        {
                            if (btn == null) continue;
                            btn.SetValue("ACSettingIndex", 0, RegistryValueKind.DWord);
                            btn.SetValue("DCSettingIndex", 0, RegistryValueKind.DWord);
                        }
                    }
                }
                using (RegistryKey hb = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Session Manager\Power", true))
                {
                    if (hb != null) hb.SetValue("HiberbootEnabled", 0, RegistryValueKind.DWord);
                }
                using (RegistryKey cb = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\ecloudsoft\Mirror\Cloudbase", true))
                {
                    if (cb != null) cb.SetValue("ShutdownFast", 0, RegistryValueKind.DWord);
                }
                using (RegistryKey ctl = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control", true))
                {
                    if (ctl != null) ctl.SetValue("WaitToKillServiceTimeout", "60000", RegistryValueKind.String);
                }
                using (RegistryKey pol = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer", true))
                {
                    if (pol != null)
                    {
                        pol.SetValue("NoClose", 1, RegistryValueKind.DWord);
                        pol.SetValue("NoLogOff", 1, RegistryValueKind.DWord);
                    }
                }
            }
            catch { }
        }

        private static void Run(string exe, string args)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(exe, args);
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.WindowStyle = ProcessWindowStyle.Hidden;
                using (Process p = Process.Start(psi)) { p.WaitForExit(20000); }
            }
            catch { }
        }

        private static void SessionLauncherThread()
        {
            Thread.Sleep(2000);
            while (_running)
            {
                try
                {
                    if (!Disabled)
                    {
                        uint session = Native.WTSGetActiveConsoleSessionId();
                        int count = 0;
                        foreach (Process p in Process.GetProcessesByName("ShutdownGuard"))
                        {
                            if (p.Id != Process.GetCurrentProcess().Id && p.SessionId == (int)session) count++;
                        }
                        if (count < 1)
                        {
                            IntPtr token;
                            if (session != 0xFFFFFFFF && Native.WTSQueryUserToken(session, out token))
                            {
                                IntPtr dup;
                                if (Native.DuplicateTokenEx(token, 0, IntPtr.Zero, 2, 1, out dup))
                                {
                                    IntPtr env;
                                    Native.CreateEnvironmentBlock(out env, dup, false);
                                    Native.STARTUPINFO si = new Native.STARTUPINFO();
                                    si.cb = Marshal.SizeOf(typeof(Native.STARTUPINFO));
                                    Native.PROCESS_INFORMATION pi;
                                    string cmd = "\"" + Path.Combine(Dir, "ShutdownGuard.exe") + "\" --session";
                                    bool ok = Native.CreateProcessAsUser(dup, null, cmd, IntPtr.Zero, IntPtr.Zero, false,
                                        0x08000000 | 0x00000400, env, null, ref si, out pi);
                                    GLog.Write("launch session guard ok=" + ok + " session=" + session + " err=" + Marshal.GetLastWin32Error());
                                    if (env != IntPtr.Zero) Native.DestroyEnvironmentBlock(env);
                                    Native.CloseHandle(dup);
                                }
                                Native.CloseHandle(token);
                            }
                        }
                    }
                }
                catch (Exception ex) { GLog.Write("session launcher error: " + ex.Message); }
                Thread.Sleep(60000);
            }
        }

        private static void WindowThread()
        {
            try
            {
                _wndProcDelegate = new Native.WndProcDelegate(WndProc);
                Native.WNDCLASSEX wc = new Native.WNDCLASSEX();
                wc.cbSize = (uint)Marshal.SizeOf(typeof(Native.WNDCLASSEX));
                wc.lpfnWndProc = _wndProcDelegate;
                wc.hInstance = Native.GetModuleHandle(null);
                wc.lpszClassName = "ShutdownGuardWndClass";
                ushort atom = Native.RegisterClassEx(ref wc);
                if (atom == 0)
                {
                    int err = Marshal.GetLastWin32Error();
                    if (err != 1410) GLog.Write("RegisterClassEx err=" + err);
                }
                IntPtr hwnd = Native.CreateWindowEx(0x00000080, "ShutdownGuardWndClass", "ShutdownGuard",
                    0x80000000, 0, 0, 0, 0, IntPtr.Zero, IntPtr.Zero, Native.GetModuleHandle(null), IntPtr.Zero);
                if (hwnd == IntPtr.Zero)
                {
                    GLog.Write("CreateWindowEx failed err=" + Marshal.GetLastWin32Error());
                    return;
                }
                Native.ShutdownBlockReasonCreate(hwnd, "ShutdownGuard 正在保护本机：禁止关机/待机");
                GLog.Write("blocking window created hwnd=" + hwnd + " session=" + Process.GetCurrentProcess().SessionId);
                Native.MSG msg;
                while (_running && Native.GetMessage(out msg, IntPtr.Zero, 0, 0) > 0)
                {
                    Native.TranslateMessage(ref msg);
                    Native.DispatchMessage(ref msg);
                }
            }
            catch (Exception ex) { GLog.Write("window thread error: " + ex.Message); }
        }

        private static IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
        {
            const uint WM_QUERYENDSESSION = 0x0011;
            const uint WM_ENDSESSION = 0x0016;
            const uint WM_DESTROY = 0x0002;
            if (msg == WM_QUERYENDSESSION)
            {
                GLog.Write("WM_QUERYENDSESSION flags=0x" + lParam.ToInt64().ToString("X") + " disabled=" + Disabled);
                if (Disabled) return new IntPtr(1);
                Native.ShutdownBlockReasonCreate(hWnd, "ShutdownGuard 正在保护本机：禁止关机/待机");
                return IntPtr.Zero; // FALSE = veto shutdown
            }
            if (msg == WM_ENDSESSION)
            {
                GLog.Write("WM_ENDSESSION wParam=" + wParam.ToInt64());
                return IntPtr.Zero;
            }
            if (msg == WM_DESTROY)
            {
                Native.PostQuitMessage(0);
                return IntPtr.Zero;
            }
            return Native.DefWindowProc(hWnd, msg, wParam, lParam);
        }

        public static int RunSession()
        {
            _running = true;
            int mySid = Process.GetCurrentProcess().SessionId;
            int myPid = Process.GetCurrentProcess().Id;
            foreach (Process p in Process.GetProcessesByName("ShutdownGuard"))
            {
                try
                {
                    if (p.Id != myPid && p.SessionId == mySid)
                    {
                        GLog.Write("session guard already running pid=" + p.Id + " session=" + mySid + " -> exit duplicate");
                        return 0;
                    }
                }
                catch { }
            }
            GLog.Write("session guard starting session=" + mySid);
            Thread j = new Thread(JiggleThread);
            j.IsBackground = true;
            j.Name = "keep-alive";
            j.Start();
            Thread t = new Thread(WindowThread);
            t.IsBackground = false;
            t.Start();
            while (t.IsAlive) Thread.Sleep(1000);
            return 0;
        }

        private static void JiggleThread()
        {
            IntPtr power = IntPtr.Zero;
            try
            {
                Native.POWER_REQUEST_CONTEXT ctx = new Native.POWER_REQUEST_CONTEXT();
                ctx.Version = 0;
                ctx.Flags = 1;
                ctx.SimpleReasonString = "ShutdownGuard keep-alive: prevent cloud desktop idle shutdown";
                power = Native.PowerCreateRequest(ref ctx);
                if (power != IntPtr.Zero)
                {
                    Native.PowerSetRequest(power, 1); // PowerRequestSystemRequired
                    Native.PowerSetRequest(power, 0); // PowerRequestDisplayRequired
                    GLog.Write("power request created (System+Display required)");
                }
            }
            catch (Exception ex) { GLog.Write("power request error: " + ex.Message); }

            uint lastJiggle = 0;
            int jiggleCount = 0;
            int lastLogMinute = -1;
            while (_running)
            {
                try
                {
                    Native.SetThreadExecutionState(0x80000000 | 0x00000001 | 0x00000002);
                    uint idle = GetIdleSeconds();
                    uint now = (uint)Environment.TickCount;
                    if (!Disabled && idle >= 8 && (now - lastJiggle) > 5000)
                    {
                        Native.POINT pt;
                        if (Native.GetCursorPos(out pt))
                        {
                            Native.SetCursorPos(pt.X + 1, pt.Y);
                            Thread.Sleep(25);
                            Native.SetCursorPos(pt.X, pt.Y);
                        }
                        Native.mouse_event(0x0001, 1, 0, 0, UIntPtr.Zero);
                        Thread.Sleep(25);
                        Native.mouse_event(0x0001, -1, 0, 0, UIntPtr.Zero);
                        lastJiggle = (uint)Environment.TickCount;
                        jiggleCount++;
                        int minute = DateTime.Now.Minute;
                        if (minute != lastLogMinute)
                        {
                            lastLogMinute = minute;
                            GLog.Write("keep-alive active: " + jiggleCount + " nudges, last idle=" + idle + "s");
                        }
                    }
                }
                catch (Exception ex) { GLog.Write("jiggle error: " + ex.Message); }
                Thread.Sleep(2000);
            }
            if (power != IntPtr.Zero) Native.CloseHandle(power);
        }

        private static uint GetIdleSeconds()
        {
            Native.LASTINPUTINFO lii = new Native.LASTINPUTINFO();
            lii.cbSize = (uint)Marshal.SizeOf(typeof(Native.LASTINPUTINFO));
            if (!Native.GetLastInputInfo(ref lii)) return 0;
            uint tick = (uint)Environment.TickCount;
            return (tick - lii.dwTime) / 1000;
        }

        public static int BlockMode(string[] args)
        {
            List<string> rest = new List<string>();
            for (int i = 1; i < args.Length; i++)
            {
                if (i == 1 && args[i].ToLowerInvariant().EndsWith("shutdown.exe")) continue;
                rest.Add(args[i]);
            }
            string line = string.Join(" ", rest.ToArray());
            GLog.Write("shutdown.exe INTERCEPTED args=[" + line + "] allowFlag=" + File.Exists(AllowShutdownFlag));
            if (File.Exists(AllowShutdownFlag))
            {
                string real = Path.Combine(Dir, "shutdown.real.exe");
                if (File.Exists(real))
                {
                    try
                    {
                        ProcessStartInfo psi = new ProcessStartInfo(real, line);
                        psi.UseShellExecute = false;
                        Process.Start(psi);
                        GLog.Write("allow-shutdown.flag present -> forwarded to shutdown.real.exe");
                        return 0;
                    }
                    catch (Exception ex) { GLog.Write("forward failed: " + ex.Message); }
                }
            }
            return 1;
        }

        public static void WriteStatus()
        {
            try
            {
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("{");
                sb.AppendLine("  \"time\": \"" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\",");
                sb.AppendLine("  \"disabled\": " + (Disabled ? "true" : "false") + ",");
                sb.AppendLine("  \"allowShutdownFlag\": " + (File.Exists(AllowShutdownFlag) ? "true" : "false") + ",");
                int n = 0;
                foreach (Process p in Process.GetProcessesByName("ShutdownGuard"))
                {
                    if (p.Id != Process.GetCurrentProcess().Id) n++;
                }
                sb.AppendLine("  \"shutdownGuardProcesses\": " + n + ",");
                sb.AppendLine("  \"service\": \"" + GetServiceState("ShutdownGuard") + "\",");
                sb.AppendLine("  \"powerButtonAction\": \"" + GetPowerButtonAction() + "\",");
                sb.AppendLine("  \"sessionId\": " + Process.GetCurrentProcess().SessionId);
                sb.AppendLine("}");
                File.WriteAllText(Path.Combine(Dir, "status.json"), sb.ToString(), Encoding.UTF8);
                GLog.Write("status written");
            }
            catch (Exception ex) { GLog.Write("status error: " + ex.Message); }
        }

        private static string GetServiceState(string name)
        {
            try
            {
                using (ServiceController sc = new ServiceController(name))
                {
                    return sc.Status.ToString();
                }
            }
            catch { return "NotFound"; }
        }

        private static string GetPowerButtonAction()
        {
            try
            {
                using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Power\User\PowerSchemes\381b4222-f694-41f0-9685-ff5bb260df2e\4f971e89-eebd-4455-a8de-9e59040e7347\7648efa3-dd9c-4e3e-b566-50f929386280"))
                {
                    if (k == null) return "missing";
                    object v = k.GetValue("ACSettingIndex");
                    return v == null ? "null" : v.ToString();
                }
            }
            catch { return "error"; }
        }
    }

    public class GuardService : ServiceBase
    {
        public GuardService()
        {
            this.ServiceName = "ShutdownGuard";
            this.CanStop = true;
            this.CanShutdown = true;
            this.AutoLog = false;
        }

        protected override void OnStart(string[] args) { Guard.Start(); }
        protected override void OnStop() { Guard.Stop(); }
        protected override void OnShutdown() { Guard.Stop(); base.OnShutdown(); }
    }

    internal static class Program
    {
        private static int Main(string[] args)
        {
            try
            {
                if (args.Length > 0)
                {
                    switch (args[0].ToLowerInvariant())
                    {
                        case "--session": return Guard.RunSession();
                        case "--block": return Guard.BlockMode(args);
                        case "--abort":
                            Guard.EnablePrivilege("SeShutdownPrivilege");
                            bool ok = Native.AbortSystemShutdown(null);
                            GLog.Write("manual abort result=" + ok + " err=" + Marshal.GetLastWin32Error());
                            return ok ? 0 : 1;
                        case "--status": Guard.WriteStatus(); return 0;
                        case "--service": ServiceBase.Run(new ServiceBase[] { new GuardService() }); return 0;
                    }
                }
                ServiceBase.Run(new ServiceBase[] { new GuardService() });
                return 0;
            }
            catch (Exception ex)
            {
                GLog.Write("fatal: " + ex);
                return 2;
            }
        }
    }
}
