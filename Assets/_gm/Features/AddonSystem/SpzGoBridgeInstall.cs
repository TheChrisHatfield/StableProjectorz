using System;
using System.IO;
using UnityEngine;

namespace spz {

	/// <summary>
	/// Tracks which host file-exchange bridges SPZ has installed on this machine, and resolves the
	/// user-writable install target for each DCC. A bridge counts as "installed" only when its plugin
	/// file is still present at the recorded path — a marker alone is not enough, so a manually deleted
	/// plugin drops the host back to not-ready rather than lighting a logo that would silently fail
	/// (spz-go-multi-dcc R13). Never targets Program Files: ZBrush and Painter both expose per-user
	/// script/plugin folders, which is where a non-elevated install belongs.
	/// </summary>
	public static class SpzGoBridgeInstall {
		/// <summary>Overridable in tests so the marker root is not the real persistentDataPath.</summary>
		public static string InstallRootOverride = null;

		static string InstallRoot() {
			if (!string.IsNullOrEmpty(InstallRootOverride)) return InstallRootOverride;
			return Path.Combine(Application.persistentDataPath, "SpzGoBridges");
		}

		static string MarkerPath(string hostId) => Path.Combine(InstallRoot(), hostId + ".installed");

		/// <summary>
		/// Records that <paramref name="hostId"/>'s bridge was copied to <paramref name="installedPluginPath"/>.
		/// Stores the path so <see cref="IsInstalled"/> can confirm the plugin still exists later.
		/// </summary>
		public static bool MarkInstalled(string hostId, string installedPluginPath) {
			if (string.IsNullOrEmpty(hostId)) return false;
			try {
				Directory.CreateDirectory(InstallRoot());
				File.WriteAllText(MarkerPath(hostId), installedPluginPath ?? "");
				return true;
			} catch (Exception e) {
				Debug.LogWarning("[SpzGoBridgeInstall] could not write marker for " + hostId + ": " + e.Message);
				return false;
			}
		}

		public static void ClearInstalled(string hostId) {
			try {
				string m = MarkerPath(hostId);
				if (File.Exists(m)) File.Delete(m);
			} catch (Exception e) {
				Debug.LogWarning("[SpzGoBridgeInstall] could not clear marker for " + hostId + ": " + e.Message);
			}
		}

		/// <summary>True only when the marker exists and the bridge entry file is still present.</summary>
		public static bool IsInstalled(string hostId) {
			if (string.IsNullOrEmpty(hostId)) return false;
			try {
				string m = MarkerPath(hostId);
				if (!File.Exists(m)) return false;
				string p = File.ReadAllText(m).Trim();
				// An empty marker used to count as installed. That lights the logo after a corrupt
				// write, and activate then fails in the DCC (R13).
				if (string.IsNullOrEmpty(p)) return false;
				if (File.Exists(p)) {
					// A marker that points at a file (older installs) must get the same startup check as a folder.
					if (!BridgeFileName(p, hostId)) return false;
					return HostStartupPresent(Path.GetDirectoryName(p), hostId);
				}
				if (!Directory.Exists(p)) return false;
				if (!DirectoryHasBridgeEntry(p, hostId)) return false;
				return HostStartupPresent(p, hostId);
			} catch {
				return false;
			}
		}

		/// <summary>A recorded file counts only when it is that host's bridge entry (or its HTTP helper beside it).</summary>
		static bool BridgeFileName(string filePath, string hostId) {
			string name = Path.GetFileName(filePath);
			if (string.Equals(name, EntryFileName(hostId), StringComparison.OrdinalIgnoreCase))
				return true;
			// A marker that points at spz_http.py still proves the install folder was populated,
			// but only if the host entry sits next to it.
			if (!string.Equals(name, "spz_http.py", StringComparison.OrdinalIgnoreCase))
				return false;
			string dir = Path.GetDirectoryName(filePath);
			return !string.IsNullOrEmpty(dir) && File.Exists(Path.Combine(dir, EntryFileName(hostId)));
		}

		/// <summary>
		/// Painter loads its bridge only through <c>python/startup/spz_go_autoload.py</c>. The marker
		/// points at <c>python/modules/SpzGo</c>, so the startup hook is checked beside it. A deleted hook
		/// would otherwise keep the logo lit while the menu never appears.
		/// </summary>
		static bool HostStartupPresent(string moduleDir, string hostId) {
			if (!string.Equals(hostId, SpzGoHosts.PainterId, StringComparison.OrdinalIgnoreCase)) return true;
			string pyRoot = Path.GetDirectoryName(Path.GetDirectoryName(moduleDir.TrimEnd('\\', '/')));
			return !string.IsNullOrEmpty(pyRoot) && File.Exists(Path.Combine(pyRoot, "startup", "spz_go_autoload.py"));
		}

		static bool DirectoryHasBridgeEntry(string dir, string hostId) {
			string entry = EntryFileName(hostId);
			if (string.IsNullOrEmpty(entry)) return false;
			if (File.Exists(Path.Combine(dir, entry))) return true;
			return File.Exists(Path.Combine(dir, "SpzGoBridge", entry));
		}

		static string EntryFileName(string hostId) {
			if (string.Equals(hostId, SpzGoHosts.ZBrushId, StringComparison.OrdinalIgnoreCase))
				return "spz_zbrush_bridge.py";
			if (string.Equals(hostId, SpzGoHosts.PainterId, StringComparison.OrdinalIgnoreCase))
				return "spz_painter_bridge.py";
			if (string.Equals(hostId, SpzGoHosts.BlenderId, StringComparison.OrdinalIgnoreCase))
				return "__init__.py";
			return null;
		}
	}
}
