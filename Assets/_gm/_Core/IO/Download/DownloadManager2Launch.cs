using System;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
using Lavender.Systems;
#endif

namespace spz {

	/// <summary>
	/// One <c>cmd.exe /c</c> for the entry bat (IL2CPP CreateProcess). Hidden stdin cannot block on pause.
	/// Stop = process tree. Never <c>TryKillProcessesOnPort</c>. Spec R4 / R4.4 / R4.6.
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
			stdoutLogPath = null;
			if(string.IsNullOrEmpty(batFullPath) || !System.IO.File.Exists(batFullPath)){ return 0; }
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
			string cwd = System.IO.Path.GetDirectoryName(batFullPath);
			string safe = batFullPath.Replace("\"", "");
			string inner;
			if(showCommandWindow){
				inner = "call \"" + safe + "\"";
			} else {
				stdoutLogPath = System.IO.Path.Combine(
					System.IO.Path.GetTempPath(),
					"spz-dm2-" + Guid.NewGuid().ToString("N") + ".log");
				inner = "call \"" + safe + "\" <nul > \"" + stdoutLogPath + "\" 2>&1";
			}
			string cmdExe = System.IO.Path.Combine(
				Environment.GetFolderPath(Environment.SpecialFolder.System), "cmd.exe");
			if(!System.IO.File.Exists(cmdExe)){ cmdExe = "C:\\Windows\\System32\\cmd.exe"; }
			string cmd = "\"" + cmdExe + "\" /c " + inner;
			var commandLine = new StringBuilder(cmd, cmd.Length + 1024);
			uint flags = CREATE_BREAKAWAY_FROM_JOB | CREATE_NEW_PROCESS_GROUP;
			if(showCommandWindow){ flags |= CREATE_NEW_CONSOLE; }
			else { flags |= CREATE_NO_WINDOW; }

			var si = new STARTUPINFO();
			si.cb = Marshal.SizeOf(si);
			si.dwFlags = STARTF_USESHOWWINDOW;
			si.wShowWindow = showCommandWindow ? (short)1 : (short)0;
			if(!CreateProcessW(null, commandLine, IntPtr.Zero, IntPtr.Zero, false, flags, IntPtr.Zero, cwd, ref si, out var pi)){
				return 0;
			}
			CloseHandle(pi.hProcess);
			CloseHandle(pi.hThread);
			return pi.dwProcessId;
#else
			return 0;
#endif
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
