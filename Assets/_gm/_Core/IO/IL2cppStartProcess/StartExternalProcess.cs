#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

namespace Lavender.Systems
{
	public static class StartExternalProcess
	{
	    //for launching the executables
	    [DllImport("shell32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	    static extern IntPtr ShellExecuteW(IntPtr hwnd, string lpOperation, string lpFile, string lpParameters, string lpDirectory, int nShowCmd);
	    const int SW_HIDE = 0;
	    const int SW_SHOW = 5;


	    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	    static extern bool CreateProcessW(
	        string lpApplicationName,
	        string lpCommandLine,
	        IntPtr lpProcessAttributes,
	        IntPtr lpThreadAttributes,
	        bool bInheritHandles,
	        uint dwCreationFlags,
	        IntPtr lpEnvironment,
	        string lpCurrentDirectory,
	        [In] ref STARTUPINFO lpStartupInfo,
	        out PROCESS_INFORMATION lpProcessInformation);


	    [DllImport("kernel32.dll", SetLastError = true)]
	    [return: MarshalAs(UnmanagedType.Bool)]
	    static extern bool CloseHandle(IntPtr hObject);


	    [DllImport("kernel32.dll", SetLastError = true)]
	    [return: MarshalAs(UnmanagedType.Bool)]
	    static extern bool TerminateProcess(IntPtr hProcess, uint uExitCode);


	    [DllImport("kernel32.dll", SetLastError = true)]
	    static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, uint dwProcessId);


	    [DllImport("kernel32.dll", SetLastError = true)]
	    static extern uint WaitForSingleObject(IntPtr hHandle, uint dwMilliseconds);


	    [DllImport("kernel32.dll", SetLastError = true)]
	    [return: MarshalAs(UnmanagedType.Bool)]
	    static extern bool GetExitCodeProcess(IntPtr hProcess, out uint lpExitCode);


	    [DllImport("kernel32.dll", SetLastError = true)]
	    static extern bool AttachConsole(uint dwProcessId);

	    [DllImport("kernel32.dll", SetLastError = true)]
	    static extern IntPtr GetConsoleWindow();

	    [DllImport("kernel32.dll", SetLastError = true)]
	    static extern bool FreeConsole();

	    const uint TH32CS_SNAPPROCESS = 0x00000002;

	    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
	    struct PROCESSENTRY32 {
	        public uint dwSize;
	        public uint cntUsage;
	        public uint th32ProcessID;
	        public IntPtr th32DefaultHeapID;
	        public uint th32ModuleID;
	        public uint cntThreads;
	        public uint th32ParentProcessID;
	        public int pcPriClassBase;
	        public uint dwFlags;
	        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
	        public string szExeFile;
	    }

	    [DllImport("kernel32.dll", SetLastError = true)]
	    static extern IntPtr CreateToolhelp32Snapshot(uint dwFlags, uint th32ProcessID);

	    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
	    static extern bool Process32FirstW(IntPtr hSnapshot, ref PROCESSENTRY32 lppe);

	    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
	    static extern bool Process32NextW(IntPtr hSnapshot, ref PROCESSENTRY32 lppe);

	    [DllImport("kernel32.dll", SetLastError = true)]
	    static extern uint GetCurrentProcessId();

	    [DllImport("user32.dll")]
	    static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

	    [DllImport("user32.dll")]
	    static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

	    [DllImport("user32.dll", SetLastError = true)]
	    static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

	    [DllImport("user32.dll")]
	    static extern bool IsWindowVisible(IntPtr hWnd);

	    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
	    static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

	    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
	    static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

	    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
	    delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

	    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
	    struct STARTUPINFO{
	        public int cb;
	        public string lpReserved;
	        public string lpDesktop;
	        public string lpTitle;
	        public uint dwX;
	        public uint dwY;
	        public uint dwXSize;
	        public uint dwYSize;
	        public uint dwXCountChars;
	        public uint dwYCountChars;
	        public uint dwFillAttribute;
	        public uint dwFlags;
	        public short wShowWindow;
	        public short cbReserved2;
	        public IntPtr lpReserved2;
	        public IntPtr hStdInput;
	        public IntPtr hStdOutput;
	        public IntPtr hStdError;
	    }

	    [StructLayout(LayoutKind.Sequential)]
	    struct PROCESS_INFORMATION{
	        public IntPtr hProcess;
	        public IntPtr hThread;
	        public uint dwProcessId;
	        public uint dwThreadId;
	    }

	    const uint NORMAL_PRIORITY_CLASS = 0x0020;
	    const uint CREATE_NO_WINDOW = 0x08000000;
	    const uint CREATE_NEW_CONSOLE = 0x00000010;
	    const uint CREATE_NEW_PROCESS_GROUP = 0x00000200;
	    /// <summary>Child survives when Unity's process job is torn down on quit (required for in-app restart).</summary>
	    const uint CREATE_BREAKAWAY_FROM_JOB = 0x01000000;
	    const uint STARTF_USESHOWWINDOW = 0x00000001;
	    const uint INFINITE = 0xFFFFFFFF;
	    // Prefer limited rights — PROCESS_ALL_ACCESS often fails OpenProcess after CreateProcess
	    // (Wait then falsely reports "exited" and callers read incomplete logs).
	    const uint PROCESS_TERMINATE = 0x0001;
	    const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
	    const uint SYNCHRONIZE = 0x00100000;
	    const uint PROCESS_WAIT_ACCESS = SYNCHRONIZE | PROCESS_QUERY_LIMITED_INFORMATION;
	    const uint PROCESS_QUERY_ACCESS = PROCESS_QUERY_LIMITED_INFORMATION;
	    const uint STILL_ACTIVE = 259;


	    public static bool Run_Exe(string filepath, string workingDir, bool hidden=false){
	        if(Path.GetExtension(filepath).ToLowerInvariant() != ".exe"){ return false; }
	        // Use ShellExecute for .exe files + request elevation (administrator rights)
	        IntPtr result = ShellExecuteW( IntPtr.Zero, "runas", filepath, null, workingDir, 
	                                        hidden? SW_HIDE : SW_SHOW );

	        if(result.ToInt64() <= 32){// ShellExecute returns a value <= 32 on error
	            int error = Marshal.GetLastWin32Error();
	            Debug.LogError($"Failed to launch exe with elevation. Error code: {error}, Error message: {new Win32Exception(error).Message}");
	            return false;
	        }
	        // Note: We can't get the process ID when using ShellExecute
	        // Return a boolean
	        Debug.Log($"Executable launched successfully with elevation: {filepath}");
	        return true; 
	    }


	    /// <param name="attachToConsole">If true, attach Unity to the child's console. Prefer false for game launches.</param>
	    /// <param name="hidden">Default true — black CMD/console stays hidden unless caller opts into a visible window.</param>
	    /// <param name="breakAwayFromJob">If true, child survives Unity quit (Job teardown). Required for Restart with addons.</param>
	    public static uint Run_Bat_or_Shortcut_or_Command( string filepath_or_command,  bool isJustFile,  string workingDir, 
	                                                        bool keepWindow=false,  bool hidden = true, bool attachToConsole = false,
	                                                        bool breakAwayFromJob = false ){
	        string fileToLaunch = "C:\\Windows\\System32\\cmd.exe";
	        string arguments = "";

	        if (isJustFile){
	            var extension = Path.GetExtension(filepath_or_command).ToLowerInvariant();
	            if (extension == ".lnk"){
	                // keepWindow: use /K so the CMD window stays open; user sees it and "start" opens the .lnk in another window
	                // When hidden, avoid "start" (always pops a visible box) — use start /B instead.
	                string prefix = keepWindow ? "/K " : "/C ";
	                arguments = hidden
	                    ? $"{prefix}start \"\" /B \"{filepath_or_command}\""
	                    : $"{prefix}start \"\" \"{filepath_or_command}\"";
	            } else if (extension == ".bat" || extension == ".cmd"){
	                // CreateProcessW cannot run .bat/.cmd directly; must run via cmd.exe
	                string prefix = keepWindow ? "/K " : "/C ";
	                arguments = $"{prefix}\"{filepath_or_command}\"";
	            } else {
	                fileToLaunch = filepath_or_command;
	            }
	        }else{// For complex commands, we'll use cmd.exe with /C to execute the command
	            // The  /C will close the window, while /K would keep it open.
	            // To remain open your command should specify  pause  inside it.
	            string prefix = keepWindow? "/K " : "/C ";
	            arguments = $"{prefix}\"{filepath_or_command}\"";
	        }
	        uint creationFlags  = NORMAL_PRIORITY_CLASS;
	        // Do not combine CREATE_NO_WINDOW with DETACHED_PROCESS — Windows ignores CREATE_NO_WINDOW in that case.
	        if (hidden)
	            creationFlags |= CREATE_NO_WINDOW;
	        // Own console for visible child when we are not attaching Unity to it (avoids FreeConsole on our process).
	        if (!hidden && !attachToConsole)
	            creationFlags |= CREATE_NEW_CONSOLE;
	        // Restart-with-addons: Unity often sits in a Job that kills children on exit. Break away or
	        // the bat/`start` relaunch dies with Application.Quit and the user only sees "closed".
	        if (breakAwayFromJob)
	            creationFlags |= CREATE_BREAKAWAY_FROM_JOB | CREATE_NEW_PROCESS_GROUP;

	        string commandLine = $"{fileToLaunch} {arguments}";
	        Debug.Log($"Attempting to execute: {commandLine}");
	        Debug.Log($"Working directory: {workingDir}");

	        // Only detach Unity's console when we plan to AttachConsole to the child.
	        // FreeConsole during "Restart with addons" (and similar) can stall/crash the player.
	        if (attachToConsole)
	            FreeConsole();

	        STARTUPINFO si = new STARTUPINFO();
	        PROCESS_INFORMATION pi;
	        si.cb = Marshal.SizeOf(si);
	        si.dwFlags = STARTF_USESHOWWINDOW;
	        si.wShowWindow = hidden ? (short)SW_HIDE : (short)1; // SW_SHOWNORMAL = 1

	        bool success = CreateProcessW(  null,  commandLine,  IntPtr.Zero,  IntPtr.Zero,  false,
	                                        creationFlags,  IntPtr.Zero,  workingDir,  ref si,  out pi );
	        if (!success){
	            int error = Marshal.GetLastWin32Error();
	            // Breakaway can fail if the process is not in a job — retry without it.
	            if (breakAwayFromJob) {
	                Debug.LogWarning($"[StartExternalProcess] Breakaway launch failed ({error}: {new Win32Exception(error).Message}) — retrying without CREATE_BREAKAWAY_FROM_JOB.");
	                uint retryFlags = creationFlags & ~(CREATE_BREAKAWAY_FROM_JOB | CREATE_NEW_PROCESS_GROUP);
	                success = CreateProcessW(null, commandLine, IntPtr.Zero, IntPtr.Zero, false,
	                    retryFlags, IntPtr.Zero, workingDir, ref si, out pi);
	            }
	            if (!success) {
	                error = Marshal.GetLastWin32Error();
	                Debug.LogError($"Failed to start process. Error code: {error}, Error message: {new Win32Exception(error).Message}");
	                return 0;
	            }
	        }
	        Debug.Log($"Process started successfully. Process ID: {pi.dwProcessId}");

	        CloseHandle(pi.hProcess);
	        CloseHandle(pi.hThread);

	        if (attachToConsole) AttachConsole(pi.dwProcessId);
	        return pi.dwProcessId;
	    }

	    /// <summary>
	    /// Open a classic console (conhost) that stays alive for the life of the window.
	    /// A GUI parent's CREATE_NEW_CONSOLE is often invisible on Windows 11; conhost is the black box.
	    /// The returned PID is that host, so callers can taskkill it to hide the window.
	    /// </summary>
	    public static uint RunVisibleConsoleBat(string batPath, string workingDir) {
	        if (string.IsNullOrEmpty(batPath)) return 0;
	        if (string.IsNullOrEmpty(workingDir))
	            workingDir = Path.GetTempPath();
	        string conhost = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "conhost.exe");
	        string quotedBat = batPath.Replace("\"", "");
	        if (File.Exists(conhost)) {
	            string commandLine = "\"" + conhost + "\" cmd.exe /k \"call \"\"" + quotedBat + "\"\"\"";
	            uint pid = CreateVisibleProcess(commandLine, workingDir);
	            if (pid != 0) return pid;
	        }
	        return Run_Bat_or_Shortcut_or_Command(
	            batPath, isJustFile: true, workingDir, keepWindow: true, hidden: false, attachToConsole: false);
	    }

	    static uint CreateVisibleProcess(string commandLine, string workingDir) {
	        STARTUPINFO si = new STARTUPINFO();
	        PROCESS_INFORMATION pi;
	        si.cb = Marshal.SizeOf(si);
	        si.dwFlags = STARTF_USESHOWWINDOW;
	        si.wShowWindow = (short)SW_SHOW;
	        bool success = CreateProcessW(null, commandLine, IntPtr.Zero, IntPtr.Zero, false,
	            NORMAL_PRIORITY_CLASS, IntPtr.Zero, workingDir, ref si, out pi);
	        if (!success) {
	            int error = Marshal.GetLastWin32Error();
	            Debug.LogWarning($"[StartExternalProcess] Visible console launch failed ({error}: {new Win32Exception(error).Message}).");
	            return 0;
	        }
	        Debug.Log($"[StartExternalProcess] Visible console PID {pi.dwProcessId}: {commandLine}");
	        CloseHandle(pi.hProcess);
	        CloseHandle(pi.hThread);
	        return pi.dwProcessId;
	    }


	    public static bool KillProcess(uint processId){
	        IntPtr hProcess = OpenProcess(PROCESS_TERMINATE, false, processId);
	        if (hProcess == IntPtr.Zero)
	            return false;

	        bool result = TerminateProcess(hProcess, 0);
	        CloseHandle(hProcess);
	        return result;
	    }

	    /// <summary>
	    /// Kill <paramref name="processId"/> and its descendants (e.g. cmd.exe → blender.exe).
	    /// Plain <see cref="KillProcess"/> leaves child Blender sessions running after install timeout.
	    /// </summary>
	    public static bool KillProcessTree(uint processId){
	        if (processId == 0) return false;
	        string workDir = Path.GetTempPath();
	        string cmd = "taskkill /PID " + processId + " /T /F";
	        uint killer = Run_Bat_or_Shortcut_or_Command(cmd, isJustFile: false, workDir, keepWindow: false, hidden: true, attachToConsole: false);
	        if (killer != 0)
	            WaitForProcessExit(killer, 5000);
	        // Fallback if taskkill unavailable
	        if (IsProcessRunning(processId))
	            return KillProcess(processId);
	        return true;
	    }

	    /// <summary>
	    /// Close the console that owns <paramref name="processId"/> (cmd / conhost / OpenConsole),
	    /// not only the python PID. A <c>start</c> window is not a child of the short-lived launcher.
	    /// Never climbs to Windows Terminal, explorer, or this process.
	    /// </summary>
	    public static void KillConsoleOwnerTree(uint processId) {
	        if (processId == 0 || processId == GetCurrentProcessId()) return;
	        uint owner = FindConsoleOwnerPid(processId);
	        if (owner == 0 || owner == GetCurrentProcessId()) return;
	        KillProcessTree(owner);
	    }

	    static List<uint> s_titledConsolePids;
	    static string s_titledConsoleFragment;
	    static uint s_titledConsoleSelfPid;

	    /// <summary>
	    /// IL2CPP cannot marshal a lambda (display-class instance method) to EnumWindows.
	    /// Static + MonoPInvokeCallback is the only form the player accepts.
	    /// </summary>
	    [AOT.MonoPInvokeCallback(typeof(EnumWindowsProc))]
	    static bool EnumWindows_CollectTitledConsoles(IntPtr hWnd, IntPtr lParam) {
	        if (!IsConsoleWindow(hWnd)) return true;
	        var title = new StringBuilder(256);
	        if (GetWindowText(hWnd, title, title.Capacity) == 0) return true;
	        if (s_titledConsoleFragment == null
	            || title.ToString().IndexOf(s_titledConsoleFragment, StringComparison.OrdinalIgnoreCase) < 0)
	            return true;
	        if (GetWindowThreadProcessId(hWnd, out uint pid) == 0) return true;
	        if (pid == 0 || pid == s_titledConsoleSelfPid) return true;
	        if (s_titledConsolePids != null)
	            s_titledConsolePids.Add(pid);
	        return true;
	    }

	    /// <summary>Close consoles whose title we set with <c>title SPZ WebUI</c> / <c>title SPZ Add-on</c>.</summary>
	    public static void KillTitledConsoles(string titleFragment) {
	        if (string.IsNullOrEmpty(titleFragment)) return;
	        s_titledConsolePids = new List<uint>();
	        s_titledConsoleFragment = titleFragment;
	        s_titledConsoleSelfPid = GetCurrentProcessId();
	        EnumWindows(EnumWindows_CollectTitledConsoles, IntPtr.Zero);
	        var pids = s_titledConsolePids;
	        s_titledConsolePids = null;
	        s_titledConsoleFragment = null;
	        if (pids == null) return;
	        foreach (uint pid in pids)
	            KillConsoleOwnerTree(pid);
	    }

	    static uint FindConsoleOwnerPid(uint processId) {
	        IntPtr snap = CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0);
	        if (snap == IntPtr.Zero || snap == new IntPtr(-1))
	            return 0;
	        try {
	            var entry = new PROCESSENTRY32 { dwSize = (uint)Marshal.SizeOf(typeof(PROCESSENTRY32)) };
	            var rows = new List<(uint pid, uint parent, string exe)>();
	            if (!Process32FirstW(snap, ref entry))
	                return 0;
	            do {
	                rows.Add((entry.th32ProcessID, entry.th32ParentProcessID, entry.szExeFile ?? ""));
	                entry.dwSize = (uint)Marshal.SizeOf(typeof(PROCESSENTRY32));
	            } while (Process32NextW(snap, ref entry));

	            uint self = GetCurrentProcessId();
	            uint current = processId;
	            uint best = 0;
	            for (int hop = 0; hop < 8; hop++) {
	                if (current == 0 || current == self) break;
	                bool found = false;
	                uint parent = 0;
	                string exe = "";
	                foreach (var row in rows) {
	                    if (row.pid != current) continue;
	                    found = true;
	                    parent = row.parent;
	                    exe = row.exe;
	                    break;
	                }
	                if (!found || !IsSafeConsoleKillExe(exe)) break;
	                best = current;
	                current = parent;
	            }
	            // Never fall back to an unsafe seed (Windows Terminal / explorer / unknown).
	            return best;
	        } finally {
	            CloseHandle(snap);
	        }
	    }

	    static bool IsSafeConsoleKillExe(string exe) {
	        if (string.IsNullOrEmpty(exe)) return false;
	        if (exe.IndexOf("WindowsTerminal", StringComparison.OrdinalIgnoreCase) >= 0) return false;
	        if (exe.IndexOf("explorer", StringComparison.OrdinalIgnoreCase) >= 0) return false;
	        return exe.IndexOf("conhost", StringComparison.OrdinalIgnoreCase) >= 0
	            || exe.IndexOf("cmd.exe", StringComparison.OrdinalIgnoreCase) >= 0
	            || exe.IndexOf("python", StringComparison.OrdinalIgnoreCase) >= 0
	            || exe.IndexOf("OpenConsole", StringComparison.OrdinalIgnoreCase) >= 0;
	    }

	    /// <summary>Current process ID (Unity/game exe). Use to avoid killing self when freeing ports.</summary>
	    public static uint GetCurrentPid() => GetCurrentProcessId();

	    public static bool IsProcessRunning(uint processId){
	        IntPtr hProcess = OpenProcess(PROCESS_QUERY_ACCESS, false, processId);
	        if (hProcess == IntPtr.Zero)
	            return false;

	        uint exitCode;
	        bool result = GetExitCodeProcess(hProcess, out exitCode);
	        CloseHandle(hProcess);

	        return result && exitCode == STILL_ACTIVE;
	    }

	    /// <summary>
	    /// Show or hide top-level windows owned by any of <paramref name="processIds"/>.
	    /// Also toggles the process console (conhost), which EnumWindows misses because that HWND
	    /// is not owned by python.exe / cmd.exe. CREATE_NO_WINDOW processes have no console (returns 0)
	    /// so callers can relaunch. Does not require restarting StableProjectorz.
	    /// Note: Win32 ShowWindow's BOOL is "was previously visible", not success — do not use it as a success check.
	    /// </summary>
	    static HashSet<uint> s_visibleWantPids;
	    static bool s_visibleWantShow;
	    static int s_visibleShowCmd;
	    static int s_visibleChanged;

	    [AOT.MonoPInvokeCallback(typeof(EnumWindowsProc))]
	    static bool EnumWindows_SetConsoleVisible(IntPtr hWnd, IntPtr lParam) {
	        if (s_visibleWantPids == null) return true;
	        if (GetWindowThreadProcessId(hWnd, out uint ownerPid) == 0) return true;
	        if (!s_visibleWantPids.Contains(ownerPid)) return true;
	        // Black box only. Do not ShowWindow every top-level window of python/cmd.
	        if (!IsConsoleWindow(hWnd)) return true;
	        // When hiding, only touch currently visible windows; when showing, also raise hidden ones.
	        if (!s_visibleWantShow && !IsWindowVisible(hWnd)) return true;
	        ShowWindow(hWnd, s_visibleShowCmd);
	        if (s_visibleWantShow)
	            ShowWindow(hWnd, 9); // SW_RESTORE — a minimized black box stays on screen after SW_SHOW.
	        s_visibleChanged++;
	        return true;
	    }

	    public static int TrySetWindowsVisibleForProcessIds(IEnumerable<uint> processIds, bool visible) {
	        if (processIds == null) return 0;
	        var want = new HashSet<uint>();
	        foreach (uint pid in processIds) {
	            if (pid != 0) want.Add(pid);
	        }
	        if (want.Count == 0) return 0;
	        var seeds = new HashSet<uint>(want);
	        ExpandWithRelatedConsolePids(want);

	        s_visibleWantPids = want;
	        s_visibleWantShow = visible;
	        s_visibleShowCmd = visible ? SW_SHOW : SW_HIDE;
	        s_visibleChanged = 0;
	        // ShowWindow returns "was previously visible", not success.
	        EnumWindows(EnumWindows_SetConsoleVisible, IntPtr.Zero);
	        int changed = s_visibleChanged;
	        s_visibleWantPids = null;
	        // AttachConsole+FreeConsole stalls the player if repeated. Use it once, and only when EnumWindows missed the console.
	        if (changed == 0)
	            changed += TrySetAttachedConsolesVisible(seeds, visible);
	        return changed;
	    }

	    static bool IsConsoleWindow(IntPtr hWnd) {
	        var name = new StringBuilder(256);
	        if (GetClassName(hWnd, name, name.Capacity) == 0)
	            return false;
	        string n = name.ToString();
	        return n == "ConsoleWindowClass"
	            || n == "CASCADIA_HOSTING_WINDOW_CLASS"
	            || n == "PseudoConsoleWindow";
	    }

	    /// <summary>
	    /// The black box HWND belongs to conhost.exe (child of cmd/python), not the launcher PID.
	    /// Add that host, plus one parent and descendant cmd/python/conhost processes, before EnumWindows.
	    /// </summary>
	    static void ExpandWithRelatedConsolePids(HashSet<uint> want) {
	        IntPtr snap = CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0);
	        if (snap == IntPtr.Zero || snap == new IntPtr(-1))
	            return;
	        try {
	            var entry = new PROCESSENTRY32 { dwSize = (uint)Marshal.SizeOf(typeof(PROCESSENTRY32)) };
	            var rows = new List<(uint pid, uint parent, string exe)>();
	            if (!Process32FirstW(snap, ref entry))
	                return;
	            do {
	                rows.Add((entry.th32ProcessID, entry.th32ParentProcessID, entry.szExeFile ?? ""));
	                entry.dwSize = (uint)Marshal.SizeOf(typeof(PROCESSENTRY32));
	            } while (Process32NextW(snap, ref entry));

	            uint self = GetCurrentProcessId();
	            var seeds = new HashSet<uint>(want);
	            foreach (var row in rows) {
	                if (row.pid == 0 || row.pid == self) continue;
	                if (!seeds.Contains(row.parent)) continue;
	                if (!IsConsoleRelatedExe(row.exe)) continue;
	                want.Add(row.pid);
	            }
	            // cmd.exe often still owns the console after python is the port listener.
	            foreach (var row in rows) {
	                if (!seeds.Contains(row.pid)) continue;
	                if (row.parent == 0 || row.parent == self) continue;
	                foreach (var parent in rows) {
	                    if (parent.pid != row.parent) continue;
	                    if (IsConsoleRelatedExe(parent.exe))
	                        want.Add(parent.pid);
	                }
	            }
	            // Second hop: conhost is sometimes parented under the cmd we just added.
	            var expanded = new HashSet<uint>(want);
	            foreach (var row in rows) {
	                if (row.pid == 0 || row.pid == self) continue;
	                if (!expanded.Contains(row.parent)) continue;
	                if (!IsConsoleRelatedExe(row.exe)) continue;
	                want.Add(row.pid);
	            }
	        } finally {
	            CloseHandle(snap);
	        }
	    }

	    static bool IsConsoleRelatedExe(string exe) {
	        if (string.IsNullOrEmpty(exe)) return false;
	        return exe.IndexOf("conhost", StringComparison.OrdinalIgnoreCase) >= 0
	            || exe.IndexOf("cmd.exe", StringComparison.OrdinalIgnoreCase) >= 0
	            || exe.IndexOf("python", StringComparison.OrdinalIgnoreCase) >= 0
	            || exe.IndexOf("WindowsTerminal", StringComparison.OrdinalIgnoreCase) >= 0
	            || exe.IndexOf("OpenConsole", StringComparison.OrdinalIgnoreCase) >= 0;
	    }

	    /// <summary>
	    /// The WebUI / addon "black box" is the console attached to the process, owned by conhost.
	    /// Attach, show or hide that window, then detach so this process does not keep the console.
	    /// </summary>
	    static int TrySetAttachedConsolesVisible(HashSet<uint> processIds, bool visible) {
	        foreach (uint pid in processIds) {
	            if (!AttachConsole(pid))
	                continue;
	            try {
	                IntPtr hwnd = GetConsoleWindow();
	                if (hwnd == IntPtr.Zero)
	                    continue;
	                ShowWindow(hwnd, visible ? SW_SHOW : SW_HIDE);
	                if (visible)
	                    ShowWindow(hwnd, 9);
	                // Only count a window that actually landed in the requested state.
	                if (IsWindowVisible(hwnd) == visible)
	                    return 1;
	            } finally {
	                FreeConsole();
	            }
	        }
	        return 0;
	    }

	    public static bool WaitForProcessExit(uint processId, int timeoutMs = -1){
	        IntPtr hProcess = OpenProcess(PROCESS_WAIT_ACCESS, false, processId);
	        int waitedMs = 0;
	        if (hProcess == IntPtr.Zero) {
	            // OpenProcess can fail while the process is still alive (rights/timing).
	            // Do not treat that as "already exited" — poll IsProcessRunning instead.
	            if (timeoutMs == 0)
	                return !IsProcessRunning(processId);
	            const int slice = 50;
	            while (timeoutMs < 0 || waitedMs < timeoutMs) {
	                if (!IsProcessRunning(processId))
	                    return true;
	                System.Threading.Thread.Sleep(slice);
	                if (timeoutMs >= 0)
	                    waitedMs += slice;
	                hProcess = OpenProcess(PROCESS_WAIT_ACCESS, false, processId);
	                if (hProcess != IntPtr.Zero)
	                    break;
	            }
	            if (hProcess == IntPtr.Zero)
	                return !IsProcessRunning(processId);
	        }

	        // Use remaining budget after any OpenProcess poll — do not restart the full timeout.
	        uint waitBudget;
	        if (timeoutMs < 0)
	            waitBudget = INFINITE;
	        else {
	            int remaining = timeoutMs - waitedMs;
	            if (remaining <= 0) {
	                CloseHandle(hProcess);
	                return !IsProcessRunning(processId);
	            }
	            waitBudget = (uint)remaining;
	        }
	        uint waitResult = WaitForSingleObject(hProcess, waitBudget);
	        CloseHandle(hProcess);

	        return waitResult != 0x00000102; // WAIT_TIMEOUT = 0x00000102
	    }
	}
}
#endif