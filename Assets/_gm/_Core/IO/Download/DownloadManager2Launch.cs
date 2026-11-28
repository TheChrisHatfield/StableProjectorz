using System;
using System.Collections.Generic;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
using Lavender.Systems;
#endif

namespace spz {

	/// <summary>
	/// One <c>cmd.exe /c</c> for the entry bat (IL2CPP CreateProcess). Hidden runs keep a real console stdin
	/// (choice / set /p / pause work); a prompt reveals the console so the user can answer.
	/// Stop = process tree. Never <c>TryKillProcessesOnPort</c>. Uninstall may also stop
	/// processes whose image lives under the pack folder (reparented portable python). Spec R4 / R4.4 / R4.6 / R4.7.
	/// </summary>
	public static class DownloadManager2Launch {

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
		[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
		static extern bool CreateProcessW(
			string lpApplicationName,
			StringBuilder lpCommandLine,
			IntPtr lpProcessAttributes,
			IntPtr lpThreadAttributes,
			bool bInheritHandles,
			uint dwCreationFlags,
			IntPtr lpEnvironment,
			string lpCurrentDirectory,
			[In] ref STARTUPINFO lpStartupInfo,
			out PROCESS_INFORMATION lpProcessInformation);

		[DllImport("kernel32.dll", SetLastError = true)]
		static extern bool CloseHandle(IntPtr hObject);

		[DllImport("kernel32.dll", SetLastError = true)]
		static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, uint dwProcessId);

		[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
		static extern bool QueryFullProcessImageNameW(IntPtr hProcess, uint dwFlags, StringBuilder lpExeName, ref uint lpdwSize);

		const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;

		[DllImport("kernel32.dll", SetLastError = true)]
		static extern IntPtr CreateToolhelp32Snapshot(uint dwFlags, uint th32ProcessID);

		[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
		static extern bool Process32FirstW(IntPtr hSnapshot, ref PROCESSENTRY32W lppe);

		[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
		static extern bool Process32NextW(IntPtr hSnapshot, ref PROCESSENTRY32W lppe);

		[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
		struct PROCESSENTRY32W {
			public uint dwSize;
			public uint cntUsage;
			public uint th32ProcessID;
			public UIntPtr th32DefaultHeapID;
			public uint th32ModuleID;
			public uint cntThreads;
			public uint th32ParentProcessID;
			public int pcPriClassBase;
			public uint dwFlags;
			[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
			public string szExeFile;
		}

		const uint TH32CS_SNAPPROCESS = 0x00000002;

		[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
		struct STARTUPINFO {
			public int cb;
			public string lpReserved;
			public string lpDesktop;
			public string lpTitle;
			public uint dwX, dwY, dwXSize, dwYSize, dwXCountChars, dwYCountChars, dwFillAttribute, dwFlags;
			public short wShowWindow;
			public short cbReserved2;
			public IntPtr lpReserved2;
			public IntPtr hStdInput, hStdOutput, hStdError;
		}

		[StructLayout(LayoutKind.Sequential)]
		struct PROCESS_INFORMATION {
			public IntPtr hProcess, hThread;
			public uint dwProcessId, dwThreadId;
		}

		const uint CREATE_NO_WINDOW = 0x08000000;
		const uint CREATE_NEW_CONSOLE = 0x00000010;
		const uint CREATE_BREAKAWAY_FROM_JOB = 0x01000000;
		const uint CREATE_NEW_PROCESS_GROUP = 0x00000200;
		const uint STARTF_USESHOWWINDOW = 0x00000001;
#endif

		public static bool IsPortListening(string host, int port){
			if(port <= 0){ return false; }
			string h = string.IsNullOrWhiteSpace(host) ? "127.0.0.1" : host.Trim();
			if(string.Equals(h, "localhost", StringComparison.OrdinalIgnoreCase)
			   || string.Equals(h, "0.0.0.0", StringComparison.OrdinalIgnoreCase)){
				h = "127.0.0.1";
			}
			try {
				using(var c = new TcpClient()){
					var ar = c.BeginConnect(h, port, null, null);
					if(!ar.AsyncWaitHandle.WaitOne(100)){
						try { c.Close(); } catch { }
						try { c.EndConnect(ar); } catch { }
						return false;
					}
					c.EndConnect(ar);
					return c.Connected;
				}
			} catch {
				return false;
			}
		}

		public static uint StartEntryBat(string batFullPath, bool showCommandWindow){
			return StartEntryBat(batFullPath, showCommandWindow, out _);
		}

		/// <param name="stdoutLogPath">Session file under %TEMP% (never extract_path). Null when the console is visible.</param>
		public static uint StartEntryBat(string batFullPath, bool showCommandWindow, out string stdoutLogPath){
			return StartEntryBat(batFullPath, showCommandWindow, false, out stdoutLogPath);
		}

		/// <param name="pipIgnoreUserConfig">
		/// When true, the child ignores pip.ini files (PIP_CONFIG_FILE=nul). A machine-wide pip.ini can add an
		/// extra index that does not resolve here, and every package lookup then waits through pip's retries.
		/// </param>
		public static uint StartEntryBat(string batFullPath, bool showCommandWindow, bool pipIgnoreUserConfig, out string stdoutLogPath){
			stdoutLogPath = null;
			if(string.IsNullOrEmpty(batFullPath) || !System.IO.File.Exists(batFullPath)){ return 0; }
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
			string cwd = System.IO.Path.GetDirectoryName(batFullPath);
			string safe = batFullPath.Replace("\"", "");
			// Both modes run the bat in a REAL console (same stdin as the visible path) so
			// choice / set /p / pause behave identically. Hidden mode only hides that console
			// window (SW_HIDE at creation) and mirrors stdout to a temp log for the dock.
			string inner;
			if(showCommandWindow){
				inner = "call \"" + safe + "\"";
			} else {
				stdoutLogPath = System.IO.Path.Combine(
					System.IO.Path.GetTempPath(),
					"spz-dm2-" + Guid.NewGuid().ToString("N") + ".log");
				inner = "call \"" + safe + "\" > \"" + stdoutLogPath + "\" 2>&1";
			}
			if(pipIgnoreUserConfig){
				inner = "set \"PIP_CONFIG_FILE=nul\" && " + inner;
			}
			// Redirected stdout is not a TTY; without this, Python keeps \r meters in the stdio buffer until
			// a newline (file finished) and the dock only ever sees 100%. Capture: install.py reporthook.
			inner = "set \"PYTHONUNBUFFERED=1\" && set \"PYTHONIOENCODING=utf-8\" && " + inner;
			string cmdExe = System.IO.Path.Combine(
				Environment.GetFolderPath(Environment.SpecialFolder.System), "cmd.exe");
			if(!System.IO.File.Exists(cmdExe)){ cmdExe = "C:\\Windows\\System32\\cmd.exe"; }
			string cmd = "\"" + cmdExe + "\" /c " + inner;
			var commandLine = new StringBuilder(cmd, cmd.Length + 1024);
			uint flags = CREATE_BREAKAWAY_FROM_JOB | CREATE_NEW_PROCESS_GROUP | CREATE_NEW_CONSOLE;

			var si = new STARTUPINFO();
			si.cb = Marshal.SizeOf(si);
			si.dwFlags = STARTF_USESHOWWINDOW;
			si.wShowWindow = showCommandWindow ? (short)1 : (short)0;
			if(!CreateProcessW(null, commandLine, IntPtr.Zero, IntPtr.Zero, false, flags, IntPtr.Zero, cwd, ref si, out var pi)){
				return 0;
			}
			uint pid = pi.dwProcessId;
			CloseHandle(pi.hProcess);
			CloseHandle(pi.hThread);
			if(!showCommandWindow){
				SetOwnedTreeWindowsVisible(pid, false);
			}
			// Record this install automatically (watch mode). Best-effort: never blocks or fails the launch.
			StartCaptureWatcher(pid, batFullPath, stdoutLogPath);
			return pid;
#else
			return 0;
#endif
		}

		/// <summary>
		/// Starts scripts\capture-install.ps1 in watch mode for a hub-started bat. It does not start the bat; it
		/// follows the hub's stdout temp log (hidden mode; null in visible mode, so samples only) and samples
		/// bytes until the hub process is gone and quiet. Failures are logged and the install continues.
		/// </summary>
		static void StartCaptureWatcher(uint pid, string batFullPath, string tailLog){
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
			try {
				if(pid == 0){ return; }
				string script = FindCaptureScript();
				if(string.IsNullOrEmpty(script)){
					UnityEngine.Debug.LogWarning("[capture] scripts\\capture-install.ps1 not found above the app; this install is not recorded.");
					return;
				}
				// IL2CPP: System.Diagnostics.Process cannot create children in the player (CreateProcess_internal).
				// Launch through StartExternalProcess (CreateProcessW), the same path the addon launchers use.
				string command = "powershell.exe -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"" + script +
					"\" -EntryBat \"" + batFullPath + "\" -WatchPid " + pid;
				if(!string.IsNullOrEmpty(tailLog)){ command += " -TailLog \"" + tailLog + "\""; }
				// hidden, breakAwayFromJob: the watcher keeps recording if Unity quits mid-install.
				uint started = StartExternalProcess.Run_Bat_or_Shortcut_or_Command(
					command, false, System.IO.Path.GetDirectoryName(script), false, true, false, true);
				if(started == 0){
					UnityEngine.Debug.LogWarning("[capture] watcher process did not start; this install is not recorded.");
				}
			} catch(Exception e){
				UnityEngine.Debug.LogWarning("[capture] watcher not started: " + e.Message);
			}
#endif
		}

		/// <summary>Finds scripts\capture-install.ps1 by walking up from the app data folder (Editor: Assets; player: *_Data).</summary>
		static string FindCaptureScript(){
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
			string dir = System.IO.Path.GetFullPath(UnityEngine.Application.dataPath);
			for(int i = 0; i < 6 && !string.IsNullOrEmpty(dir); i++){
				string candidate = System.IO.Path.Combine(dir, "scripts", "capture-install.ps1");
				if(System.IO.File.Exists(candidate)){ return candidate; }
				dir = System.IO.Path.GetDirectoryName(dir);
			}
#endif
			return null;
		}

		/// <summary>
		/// Hide or show consoles for the hub-owned cmd PID. Does not start a second bat.
		/// Hub-owned bats run in a real console that starts hidden (SW_HIDE). Reveal/hide by PID is best-effort:
		/// console windows may be owned by conhost, so a missed window is not a launch failure. Spec R4 rule 4.
		/// </summary>
		public static void SetOwnedTreeWindowsVisible(uint pid, bool visible){
			if(pid == 0){ return; }
			SetTrackedWindowsVisible(CollectOwnedTreePids(pid), visible);
		}

		public static void SetTrackedWindowsVisible(IList<uint> pids, bool visible){
			if(pids == null || pids.Count == 0){ return; }
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
			StartExternalProcess.TrySetWindowsVisibleForProcessIds(pids, visible);
#endif
		}

		/// <summary>
		/// cmd.exe /c often exits while python (or start) keeps running. Keep those PIDs so Stop/hide still work.
		/// </summary>
		public static void RefreshOwnedTree(uint rootPid, List<uint> tracked){
			if(tracked == null){ return; }
			uint self = CurrentProcessId();
			var set = new HashSet<uint>();
			if(rootPid != 0 && rootPid != self){ set.Add(rootPid); }
			for(int i = 0; i < tracked.Count; i++){
				if(tracked[i] != 0 && tracked[i] != self){ set.Add(tracked[i]); }
			}
			var seeds = new List<uint>(set);
			for(int s = 0; s < seeds.Count; s++){
				var tree = CollectOwnedTreePids(seeds[s]);
				for(int t = 0; t < tree.Count; t++){
					if(tree[t] != 0 && tree[t] != self){ set.Add(tree[t]); }
				}
			}
			tracked.Clear();
			foreach(uint pid in set){
				if(pid != 0 && pid != self && IsOwnedProcessRunning(pid)){ tracked.Add(pid); }
			}
		}

		public static uint FirstLivePid(List<uint> tracked){
			if(tracked == null){ return 0; }
			for(int i = 0; i < tracked.Count; i++){
				if(IsOwnedProcessRunning(tracked[i])){ return tracked[i]; }
			}
			return 0;
		}

		public static void StopTrackedProcesses(List<uint> tracked){
			if(tracked == null || tracked.Count == 0){ return; }
			var copy = new List<uint>(tracked);
			tracked.Clear();
			uint self = CurrentProcessId();
			for(int i = 0; i < copy.Count; i++){
				if(copy[i] == 0 || copy[i] == self){ continue; }
				if(IsOwnedProcessRunning(copy[i])){
					StopOwnedTree(copy[i]);
				}
			}
		}

		/// <summary>
		/// Stop processes whose executable is under <paramref name="directory"/> (portable python / venv).
		/// Not a port kill: a server whose image is outside this folder is left running. Spec R4.7.
		/// </summary>
		public static int StopProcessesWithImageUnder(string directory){
			if(string.IsNullOrEmpty(directory)){ return 0; }
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
			string prefix;
			try { prefix = System.IO.Path.GetFullPath(directory); }
			catch { return 0; }
			if(!System.IO.Directory.Exists(prefix)){ return 0; }
			uint self = CurrentProcessId();
			var pidToParent = new Dictionary<uint, uint>();
			IntPtr snap = CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0);
			if(snap == IntPtr.Zero || snap == new IntPtr(-1)){ return 0; }
			try {
				var pe = new PROCESSENTRY32W();
				pe.dwSize = (uint)Marshal.SizeOf(pe);
				if(!Process32FirstW(snap, ref pe)){ return 0; }
				do {
					if(pe.th32ProcessID != 0 && pe.th32ProcessID != self){
						pidToParent[pe.th32ProcessID] = pe.th32ParentProcessID;
					}
					pe.dwSize = (uint)Marshal.SizeOf(pe);
				} while(Process32NextW(snap, ref pe));
			} finally {
				CloseHandle(snap);
			}
			var underPack = new HashSet<uint>();
			foreach(uint pid in pidToParent.Keys){
				if(!TryGetProcessImagePath(pid, out string image)){ continue; }
				if(!DownloadManager2Paths.StaysUnderDirectory(prefix, image)){ continue; }
				underPack.Add(pid);
			}
			int n = 0;
			foreach(uint pid in underPack){
				uint ppid;
				// KillProcessTree is taskkill /T; children in this set are already covered.
				if(pidToParent.TryGetValue(pid, out ppid) && underPack.Contains(ppid) && ppid != pid){
					continue;
				}
				StopOwnedTree(pid);
				n++;
			}
			return n;
#else
			return 0;
#endif
		}

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
		static bool TryGetProcessImagePath(uint pid, out string image){
			image = null;
			if(pid == 0){ return false; }
			IntPtr h = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
			if(h == IntPtr.Zero){ return false; }
			try {
				var sb = new StringBuilder(32768);
				uint size = (uint)sb.Capacity;
				if(!QueryFullProcessImageNameW(h, 0, sb, ref size) || size == 0){ return false; }
				image = StripExtendedPathPrefix(sb.ToString());
				if(string.IsNullOrEmpty(image)){ return false; }
				try { image = System.IO.Path.GetFullPath(image); }
				catch { return !string.IsNullOrEmpty(image); }
				return true;
			} finally {
				CloseHandle(h);
			}
		}

		/// <summary><c>\\?\C:\…</c> / <c>\\?\UNC\…</c> from QueryFullProcessImageName must match a normal pack path.</summary>
		static string StripExtendedPathPrefix(string path){
			if(string.IsNullOrEmpty(path)){ return path; }
			if(path.StartsWith(@"\\?\UNC\", StringComparison.OrdinalIgnoreCase)){
				return @"\\" + path.Substring(8);
			}
			if(path.StartsWith(@"\\?\", StringComparison.Ordinal)){
				return path.Substring(4);
			}
			return path;
		}
#endif

		static uint CurrentProcessId(){
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
			return StartExternalProcess.GetCurrentPid();
#else
			return 0;
#endif
		}

		static List<uint> CollectOwnedTreePids(uint rootPid){
			var tree = new List<uint>();
			if(rootPid == 0){ return tree; }
			tree.Add(rootPid);
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
			IntPtr snap = CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0);
			if(snap == IntPtr.Zero || snap == new IntPtr(-1)){ return tree; }
			try {
				var pe = new PROCESSENTRY32W();
				pe.dwSize = (uint)Marshal.SizeOf(pe);
				if(!Process32FirstW(snap, ref pe)){ return tree; }
				var rows = new List<KeyValuePair<uint, uint>>();
				do {
					if(pe.th32ProcessID != 0){
						rows.Add(new KeyValuePair<uint, uint>(pe.th32ProcessID, pe.th32ParentProcessID));
					}
					pe.dwSize = (uint)Marshal.SizeOf(pe);
				} while(Process32NextW(snap, ref pe));
				var set = new HashSet<uint>{ rootPid };
				bool grew = true;
				while(grew){
					grew = false;
					for(int i = 0; i < rows.Count; i++){
						if(set.Contains(rows[i].Value) && set.Add(rows[i].Key)){
							tree.Add(rows[i].Key);
							grew = true;
						}
					}
				}
			} finally {
				CloseHandle(snap);
			}
#endif
			return tree;
		}

		public static bool IsOwnedProcessRunning(uint pid){
			if(pid == 0){ return false; }
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
			return StartExternalProcess.IsProcessRunning(pid);
#else
			return false;
#endif
		}

		public static bool StopOwnedTree(uint pid){
			if(pid == 0){ return false; }
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
			return StartExternalProcess.KillProcessTree(pid);
#else
			return false;
#endif
		}
	}
}
